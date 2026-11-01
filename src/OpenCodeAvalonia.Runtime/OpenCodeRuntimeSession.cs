using System.Collections.ObjectModel;
using System.Collections.Frozen;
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
using System.Threading.Channels;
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
    IOpenCodeTranscriptHistorySession,
    IOpenCodeRuntimeActionSession,
    IOpenCodeTaskProgressSession,
    IOpenCodeApprovalHistorySession,
    IOpenCodeRoutedPendingInteractionSession
{
    private static readonly Regex DefaultSessionTitlePattern = new(
        "^(New session|Child session) - \\d{4}-\\d{2}-\\d{2}T\\d{2}:\\d{2}:\\d{2}\\.\\d{3}Z$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly TimeSpan EventReconnectDelay = TimeSpan.FromSeconds(1);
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
    private const int MaxDiagnosticErrorChars = 512;
    private const int MaxDiagnosticMetadataChars = 128;
    private const int ApprovalHistorySchemaVersion = 1;
    private const int MaxApprovalHistoryPatterns = 32;
    private const int MaxApprovalHistoryTextChars = 1000;
    private const string ActiveSessionDeletedError = "The active OpenCode session was deleted. Retained transcript state remains inspectable, but this Runtime cannot recreate the deleted session.";
    private const string RuntimeTerminalPromptMetadataSourceKey = "source";
    private const string RuntimeTerminalPromptErrorSource = "opencodeavalonia_runtime_prompt_error";
    private const string RuntimeTerminalPromptInterruptedSource = "opencodeavalonia_runtime_prompt_interrupted";
    private const string RuntimeTerminalPromptMessageIdMetadataKey = "prompt_message_id";
    private static JsonSerializerOptions SnapshotJsonOptions => OpenCodeSessionSnapshotEnvelope.SerializerOptions;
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
    private readonly List<ChangedObserverRegistration> _changedObservers = [];
    private readonly List<ObserverRegistration<OpenCodeSessionCatalogInvalidatedEventArgs>> _catalogObservers = [];
    private bool _observerRegistrationClosed;
    private readonly CancellationTokenSource _disposeCts = new();
    private readonly CancellationTokenSource _mutationAdmissionCts = new();
    private readonly SemaphoreSlim _sessionLifecycleLock = new(1, 1);
    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private readonly SemaphoreSlim _stagedContextOperationLock = new(1, 1);
    private readonly SemaphoreSlim _sessionMutationLock = new(1, 1);
    private readonly SemaphoreSlim _eventApplicationLock = new(1, 1);
    private readonly SemaphoreSlim _terminalBoundaryLock = new(1, 1);
    // Serializes live transcript/session refresh merge state shared by refresh, SSE handlers, and submit rollback.
    // Callers must release it before raising Changed; route-state updates under this lock suppress direct notification.
    private readonly SemaphoreSlim _stateLock = new(1, 1);
    private readonly object _eventLoopSync = new();
    private readonly object _globalConnectionBaselineSync = new();
    private readonly object _refreshSync = new();
    private readonly object _eventPersistenceSync = new();
    private readonly object _terminalSubscriptionDisposalSync = new();
    private readonly object _terminalTransitionSync = new();
    private readonly object _notificationSuppressionSync = new();
    private readonly object _streamingDeltaFlushSync = new();
    private readonly object _stagedContextSync = new();
    private readonly object _diagnosticSync = new();
    private readonly object _approvalHistorySync = new();
    private readonly object _compactRequestObserverSync = new();
    private readonly SemaphoreSlim _approvalHistoryOperationLock = new(1, 1);
    private readonly TaskCompletionSource _disposeCompletion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Queue<OpenCodeRuntimeDiagnosticEvent> _diagnosticEvents = new();
    private readonly Queue<OpenCodeRuntimeDiagnosticRefresh> _diagnosticRefreshes = new();
    private readonly Queue<OpenCodeRuntimePermissionRouteDiagnostic> _permissionRouteDiagnostics = new();
    private readonly Queue<OpenCodeRuntimeTaskMetadataTransition> _taskMetadataTransitions = new();
    private readonly StagedContextCoordinator _stagedContextCoordinator = new();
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
    internal Func<string, CancellationToken, Task>? SelectedEventBeforeApplyForTestingAsync { get; set; }
    private OpenCodeGlobalEventSubscription? _catalogGlobalEventSubscription;
    private OpenCodeGlobalEventHub? _diagnosticGlobalEventHub;
    private Action<OpenCodeGlobalEventHubDiagnosticEvent>? _diagnosticGlobalEventHubHandler;
    private CancellationTokenSource? _catalogGlobalEventCts;
    private GlobalConnectionBaselineOwner? _globalConnectionBaselineOwner;
    private GlobalConnectionBaselineAcquisition? _globalConnectionBaselineAcquisition;
    private TaskCompletionSource<long> _perSessionConnectionReady = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private long _perSessionConnectionEpoch;
    private long _eventConnectionGeneration;
    private long _eventConnectionEpoch;
    private bool _eventConnectionRetired = true;
    private long _eventPermitGeneration;
    private long _eventPermitEpoch;
    private string? _eventLoopSessionId;
    private long _eventLoopGeneration;
    private long _catalogGlobalEventGeneration;
    private Task? _refreshTask;
    private Task _eventPersistenceTask = Task.CompletedTask;
    private Task _terminalSubscriptionDisposalTask = Task.CompletedTask;
    private Task _terminalTransitionTask = Task.CompletedTask;
    private Task _compactRequestObserverDrain = Task.CompletedTask;
    private CancellationTokenSource _compactRequestObserverAdmissionCts = new();
    private bool _compactRequestObserverAdmissionClosed;
    private bool _eventPersistenceClosed;
    private bool _terminalSubscriptionDisposalClosed;
    private CancellationTokenSource? _streamingDeltaFlushCts;
    private Task? _streamingDeltaFlushTask;
    private int _refreshQueued;
    private OpenCodeSessionChangeKind _queuedRefreshKind = OpenCodeSessionChangeKind.None;
    private RuntimeRefreshPlan _queuedRefreshPlan = RuntimeRefreshPlan.None;
    private string? _queuedRefreshEventSessionId;
    private RuntimeEventConnectionOwnership? _queuedRefreshConnectionOwnership;
    private CancellationToken _queuedRefreshConnectionCancellationToken;
    private bool _disposed;
    private bool _upstreamBusy;
    private int? _retryAttempt;
    private string? _retryMessage;
    private string? _latestSubmittedPromptMessageId;
    private string? _cancelledPromptMessageId;
    private bool _classifyIdleUnfinishedLatestUserTurnAsInterrupted;
    private OpenCodeModelSelection? _preferredModel;
    private bool _hasExplicitPreferredModel;
    private string? _preferredAgent;
    private bool _hasExplicitPreferredAgent;
    private IReadOnlyList<OpenCodeMessage> _liveMessages = Array.Empty<OpenCodeMessage>();
    private IReadOnlyList<OpenCodeMessage> _localPresentationMessages = Array.Empty<OpenCodeMessage>();
    private Dictionary<string, List<string>> _livePartIdsByMessageId = new(StringComparer.Ordinal);
    private Dictionary<string, long> _liveMessageUpdateRevisions = new(StringComparer.Ordinal);
    private Dictionary<string, Dictionary<string, long>> _livePartUpdateRevisionsByMessageId = new(StringComparer.Ordinal);
    private Dictionary<(string MessageId, string PartId), LiveTextDeltaAccumulator> _liveTextDeltaAccumulators = [];
    private HashSet<string> _optimisticRollbackMessageIds = new(StringComparer.Ordinal);
    private HashSet<string> _activePendingSubmittedPromptPreexistingMessageIds = new(StringComparer.Ordinal);
    private HashSet<string> _retiredSubmittedPromptSourceMessageIds = new(StringComparer.Ordinal);
    private SubmittedPromptTurnState? _activeSubmittedPromptTurn;
    private long _submittedPromptGeneration;
    private string? _activePendingSubmittedPromptProvisionalMessageId;
    private Dictionary<int, string> _activePendingSubmittedPromptProvisionalPartIdsByIndex = [];
    private readonly Dictionary<string, long> _removedLiveMessageRevisions = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Dictionary<string, long>> _removedLivePartRevisionsByMessageId = new(StringComparer.Ordinal);
    private readonly HashSet<string> _knownExistingReplaySourceMessageIds = new(StringComparer.Ordinal);

    private IReadOnlySet<string> _physicallyRetiredTranscriptOwnerIds =
        Array.Empty<string>().ToFrozenSet(StringComparer.Ordinal);
    public IReadOnlySet<string> PhysicallyRetiredTranscriptOwnerIds => _physicallyRetiredTranscriptOwnerIds;
    private TranscriptAcquisitionEventState? _activeTranscriptAcquisition;
    private long _transcriptAcquisitionGeneration;
    private OpenCodeApprovalRequest? _livePendingApproval;
    private OpenCodeQuestionRequest? _livePendingQuestion;
    private IReadOnlyList<OpenCodeSessionReference> _routeChildSessionReferences = Array.Empty<OpenCodeSessionReference>();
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
    private string? _revertPartId;
    private TranscriptPhysicalPosition? _revertMessagePosition;
    private OpenCodeRuntimeBootstrapFacts _runtimeBootstrapFacts = OpenCodeRuntimeBootstrapFacts.Empty;
    private readonly RuntimeRouteSupportEnvelope _routeSupport = new();
    private int _pendingStreamingDeltaCharacters;
    private OpenCodeSessionChangeKind _pendingStreamingDeltaChangeKind;
    private bool _pendingStreamingDeltaTerminalBoundaryCapture;
    private string? _pendingStreamingDeltaSessionId;
    private RuntimeEventConnectionOwnership? _pendingStreamingDeltaConnectionOwnership;
    private DateTimeOffset _lastStreamingDeltaNotificationUtc = DateTimeOffset.MinValue;
    private long _diagnosticSequence;
    private long _liveTranscriptRevision;
    private long _refreshGeneration;
    private long _sessionInfoRevision;
    private long _statusRevision;
    private long _todoRevision;
    private long _childrenRevision;
    private long _streamingDeltaFlushGeneration;
    private long _operatorStateRevision;
    private long _terminalFaultRefreshGeneration = -1;
    private Exception? _terminalRuntimeFailure;
    private long _terminalGeneration;
    private int _terminalBoundaryIntentCount;
    private int _notificationSuppressionCount;
    private ChangedObserverNotification? _suppressedChangedNotification;
    private int _disposeStarted;
    private string? _frozenNotificationSessionId;
    private long _frozenNotificationEventLoopGeneration;
    private readonly object _interactionResponseSync = new();
    private readonly HashSet<InteractionResponseKey> _attemptedInteractionResponses = [];
    private readonly Dictionary<(string Kind, string SessionId, string RequestId), InteractionRevisionState> _interactionRequestRevisions = [];
    private long _interactionRequestRevisionSequence;
    private long _diagnosticRefreshSummarySequence;
    private long _diagnosticRefreshQueueSequence;
    private DateTimeOffset? _diagnosticRefreshQueuedAtUtc;
    private string _diagnosticQueuedRefreshSource = "unknown";
    private int _diagnosticQueuedRefreshCoalescedCount;
    private OpenCodeRuntimeDiagnosticSidecarProvenance? _diagnosticSidecarProvenance;
    private DateTimeOffset _lastOptimisticMessageCreatedAtUtc = DateTimeOffset.MinValue;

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
        TargetedStatus,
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

    private enum StagedOperationKind
    {
        Prompt,
        Stage,
        Clear,
    }

    private enum StagedReceiptPhase
    {
        Dispatching,
        Unknown,
        AdmittedAwaitingConversion,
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

    private readonly record struct RuntimeRefreshResult(
        OpenCodeSessionChangeKind ChangeKind,
        string PublicationSessionId,
        long PublicationRefreshGeneration,
        RuntimeEventConnectionOwnership? ConnectionOwnership,
        bool CaptureTerminalBoundary);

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
        TranscriptBaseline = OpenCodeTranscriptBaseline.Empty;
        _residentCompactionRegions = Array.Empty<OpenCodeCompactionRegionDescriptor>();
        _compactionRegionEndCursorsByMarkerId.Clear();
        SelectedCompactionRegion = OpenCodeCompactionRegionBody.Empty;
        ToolActivities = Array.Empty<OpenCodeToolActivity>();
        ChildTaskActivitySummaries = new ReadOnlyDictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary>(
            new Dictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary>());
        TodoItems = Array.Empty<OpenCodeTodoItem>();
        Capabilities = OpenCodeSessionCapabilities.Empty;
    }

    private static string? ResolveSidecarEnvironmentRoot(
        OpenCodeRuntimeConfiguration configuration,
        OpenCodeRuntimeAcquisitionKind acquisitionKind)
    {
        if (acquisitionKind == OpenCodeRuntimeAcquisitionKind.ExternalEndpoint
            || acquisitionKind == OpenCodeRuntimeAcquisitionKind.ManagedWsl)
        {
            return null;
        }

        return OpenCodeSidecarConnectionSecurity.ResolvePrivateSidecarStateRoot(
            configuration.PrivateSidecarStateRoot);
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

    public OpenCodeTranscriptBaseline TranscriptBaseline { get; private set; }

    public OpenCodeCompactionRegionBody SelectedCompactionRegion { get; private set; }

    public IReadOnlyList<OpenCodeToolActivity> ToolActivities { get; private set; }

    public IReadOnlyList<OpenCodeChildTaskLifecycle> ChildTaskLifecycles => GetChildTaskLifecycles();

    public IReadOnlyDictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary> ChildTaskActivitySummaries { get; private set; }

    public IReadOnlyList<OpenCodeTodoItem> TodoItems { get; private set; }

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
                var available = AvailableStagedContextsLocked();
                return available.Count == 0
                    ? OpenCodeStagedContextStatus.Empty
                    : new OpenCodeStagedContextStatus(
                        available.Count,
                        available.Values.Sum(static context => context.ByteCount),
                        available.Values.Sum(static context => context.EstimatedTokenCount));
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
                if (_observerRegistrationClosed)
                {
                    return;
                }

                _changedObservers.Add(new ChangedObserverRegistration(
                    value,
                    new BoundedSemanticObserverLane<ChangedObserverNotification>(
                        1,
                        static _ => "changed",
                        MergeChangedNotifications,
                        notification => DispatchChangedNotification(value, notification))));
            }
        }
        remove => RemoveChangedObserver(value);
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
                if (_observerRegistrationClosed)
                {
                    return;
                }

                _catalogObservers.Add(new ObserverRegistration<OpenCodeSessionCatalogInvalidatedEventArgs>(
                    value,
                    new BoundedSemanticObserverLane<RuntimeObserverNotification<OpenCodeSessionCatalogInvalidatedEventArgs>>(
                        4,
                        static notification => notification.Args.Kind.ToString(),
                        static (existing, next) => existing with
                        {
                            Args = new OpenCodeSessionCatalogInvalidatedEventArgs(
                                next.Args.Kind,
                                string.Equals(existing.Args.SessionId, next.Args.SessionId, StringComparison.Ordinal) ? next.Args.SessionId : null),
                        },
                        notification => value(this, notification.Args))));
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

    internal IReadOnlyList<OpenCodeRuntimeGlobalHubDiagnosticFact> ExportGlobalHubDiagnosticHistory()
    {
        lock (_diagnosticSync)
        {
            return _diagnosticEvents
                .Where(static entry => string.Equals(entry.Kind, "global-hub", StringComparison.Ordinal))
                .TakeLast(200)
                .Select(static entry => new OpenCodeRuntimeGlobalHubDiagnosticFact(
                    entry.GlobalEventLogicalByteCount,
                    entry.GlobalEventPhysicalLineByteCount,
                    entry.GlobalEventType ?? "other",
                    entry.GlobalEventAcquisitionMode ?? "other",
                    entry.GlobalEventOutcome ?? "other",
                    entry.GlobalEventTerminalClassification))
                .ToArray();
        }
    }

    private static string ProjectGlobalHubEventType(string? value)
    {
        return value is "server.connected" or "server.heartbeat" or "server.instance.disposed" or "global.disposed"
            or "session.status" or "session.idle"
            or "permission.asked" or "permission.updated" or "permission.replied"
            or "question.asked" or "question.replied" or "question.rejected"
            or "message.updated" or "message.removed"
            or "message.part.updated" or "message.part.delta" or "message.part.removed"
            or "session.updated" or "todo.updated" or "session.created" or "session.deleted"
            or "session.diff" or "session.compacted" or "compaction.catalog.changed" or "session.error"
            ? value!
            : "other";
    }

    private static string ProjectGlobalHubAcquisitionMode(string? value)
    {
        return value is "BuiltInCurrentRid" or "ManagedWsl" or "ExternalEndpoint" ? value! : "other";
    }

    private static string ProjectGlobalHubOutcome(string? value)
    {
        return value is "accepted" or "connected" or "delivered" or "dropped" or "ignored"
            or "reconnecting" or "rejected" or "terminal"
            ? value!
            : "other";
    }

    private static string? ProjectGlobalHubTerminalClassification(string? value)
    {
        if (value is null)
        {
            return null;
        }

        return value is "authorization-failed" or "endpoint-liveness-failed"
            or "startup-deadline-terminal" or "protocol-or-transport-terminal"
            or "workspace-instance-disposed" or "global-disposed"
            ? value!
            : "other";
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
                .Where(static entry => entry.EventType is "permission.asked" or "permission.replied" or "question.asked" or "question.replied" or "question.rejected")
                .TakeLast(historyLimit)
                .ToArray();
            var refreshSummaries = Array.Empty<OpenCodeRuntimePermissionDebugRefreshProjection>();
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

    private void RecordTaskMetadataTransitionFromPartElement(
        string source,
        string action,
        string? messageId,
        string? partId,
        JsonElement part)
    {
        if (!string.Equals(GetOptionalString(part, "type"), "tool", StringComparison.OrdinalIgnoreCase)
            || !OpenCodeToolIdentity.Is(GetOptionalString(part, "tool"), "task"))
        {
            return;
        }

        var stateMetadataPresent = false;
        var topLevelMetadataPresent = false;
        var stateMetadataChildPresent = false;
        var topLevelMetadataChildPresent = false;
        var authoritative = false;
        string? childSessionId = null;
        string? parentSessionId = null;

        if (part.TryGetProperty("state", out var state) && state.ValueKind == JsonValueKind.Object
            && state.TryGetProperty("metadata", out var stateMetadata) && stateMetadata.ValueKind == JsonValueKind.Object)
        {
            stateMetadataPresent = true;
            stateMetadataChildPresent = TaskMetadataHasChildSessionId(stateMetadata);
            authoritative = TryGetTaskMetadataIdentity(
                stateMetadata,
                SessionId,
                out childSessionId,
                out parentSessionId);
        }

        if (!authoritative
            && part.TryGetProperty("metadata", out var topLevelMetadata)
            && topLevelMetadata.ValueKind == JsonValueKind.Object)
        {
            topLevelMetadataPresent = true;
            topLevelMetadataChildPresent = TaskMetadataHasChildSessionId(topLevelMetadata);
            authoritative = TryGetTaskMetadataIdentity(
                topLevelMetadata,
                SessionId,
                out childSessionId,
                out parentSessionId);
        }

        var hasAnyMetadata = stateMetadataPresent || topLevelMetadataPresent;
        var transition = new OpenCodeRuntimeTaskMetadataTransition(
            Interlocked.Increment(ref _diagnosticSequence),
            DateTimeOffset.UtcNow,
            NormalizeDiagnosticMetadata(source) ?? "unknown",
            NormalizeDiagnosticMetadata(action) ?? "unknown",
            NormalizeDiagnosticMetadata(messageId),
            NormalizeDiagnosticMetadata(partId),
            NormalizeDiagnosticMetadata(GetOptionalString(part, "callID") ?? GetOptionalString(part, "callId")),
            part.TryGetProperty("state", out var statusState) && statusState.ValueKind == JsonValueKind.Object
                ? NormalizeDiagnosticMetadata(GetOptionalString(statusState, "status"))
                : null,
            true,
            stateMetadataPresent,
            topLevelMetadataPresent,
            stateMetadataChildPresent,
            topLevelMetadataChildPresent,
            authoritative,
            TokenizeTaskDiagnosticIdentifier("childSession", childSessionId),
            TokenizeTaskDiagnosticIdentifier("session", parentSessionId),
            authoritative
                ? "task-metadata.authoritative-child-present"
                : hasAnyMetadata
                    ? "task-metadata.present-without-authoritative-child"
                    : "task-metadata.absent");
        lock (_diagnosticSync)
        {
            _taskMetadataTransitions.Enqueue(transition);
            while (_taskMetadataTransitions.Count > MaxTaskMetadataTransitions)
            {
                _taskMetadataTransitions.Dequeue();
            }
        }
    }

    private static string? TokenizeTaskDiagnosticIdentifier(string kind, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"{kind}\0{value.Trim()}"));
        return $"{kind}:{Convert.ToHexString(bytes, 0, 8).ToLowerInvariant()}";
    }

    private static string? NormalizeDiagnosticMetadata(string? value, int maxChars = MaxDiagnosticMetadataChars)
    {
        if (string.IsNullOrWhiteSpace(value) || maxChars <= 0)
        {
            return null;
        }

        var trimmed = value.Trim();
        StringBuilder? builder = null;
        for (var index = 0; index < trimmed.Length; index++)
        {
            var character = trimmed[index];
            if (!char.IsControl(character))
            {
                builder?.Append(character);
                continue;
            }

            builder ??= new StringBuilder(trimmed.Length).Append(trimmed, 0, index);
            if (character is '\r' or '\n' or '\t')
            {
                builder.Append(' ');
            }
        }

        var normalized = builder?.ToString() ?? trimmed;
        if (normalized.Length == 0)
        {
            return null;
        }

        return normalized.Length <= maxChars ? normalized : normalized[..maxChars];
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

        var initializingCommit = await MutatePublicStateAsync(
            () =>
            {
                SetState(OpenCodeSessionState.Initializing, "Starting OpenCode runtime...");
                return true;
            },
            cancellationToken).ConfigureAwait(false);
        NotifyChanged(initializingCommit.ChangeKind);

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
                            ResolveSidecarEnvironmentRoot(_configuration, _acquisitionKind),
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
            var loadedCapabilities = await LoadCapabilitiesAsync(cancellationToken).ConfigureAwait(false);
            var capabilitiesCommit = await MutatePublicStateAsync(
                () =>
                {
                    Capabilities = loadedCapabilities;
                    return true;
                },
                cancellationToken).ConfigureAwait(false);
            NotifyChanged(capabilitiesCommit.ChangeKind);

            if (!string.IsNullOrWhiteSpace(_configuration.ExistingSessionId))
            {
                var sessionInfo = await AttachSessionAsync(_configuration.ExistingSessionId!, cancellationToken).ConfigureAwait(false);
                // The mandatory connection baseline is the sole publication for the new owner
                // and always includes transcript and tool-activity state.
                var sessionInfoChangeKind = await ApplySessionInfoAsync(sessionInfo, cancellationToken).ConfigureAwait(false);
                _classifyIdleUnfinishedLatestUserTurnAsInterrupted = true;
                var initialBaselineContribution = sessionInfoChangeKind;
                await StartEventLoopIfNeededAsync(
                    initialBaselineContribution,
                    cancellationToken).ConfigureAwait(false);
                _ = await RefreshInitialSessionBaselineAsync(cancellationToken).ConfigureAwait(false);
                return;
            }

            if (_configuration.CreateSessionOnStart)
            {
                await RestoreLatestAutosaveIfEnabledAsync(cancellationToken).ConfigureAwait(false);
                if (!HasActiveSession)
                {
                    await EnsureActiveSessionAsync(cancellationToken).ConfigureAwait(false);
                }
                _ = await RefreshInitialSessionBaselineAsync(cancellationToken).ConfigureAwait(false);
                return;
            }

            await RestoreLatestAutosaveIfEnabledAsync(cancellationToken).ConfigureAwait(false);
            if (!HasActiveSession)
            {
                var readyCommit = await MutatePublicStateAsync(
                    () =>
                    {
                        SetState(OpenCodeSessionState.Ready, "Runtime ready");
                        return true;
                    },
                    cancellationToken).ConfigureAwait(false);
                NotifyChanged(readyCommit.ChangeKind);
            }
        }
        catch (Exception ex)
        {
            if (ex is not OperationCanceledException)
            {
                var faultCommit = await MutatePublicStateAsync(
                    () =>
                    {
                        LastError = ex.Message;
                        SetState(OpenCodeSessionState.Faulted, ex.Message);
                        return true;
                    },
                    CancellationToken.None).ConfigureAwait(false);
                NotifyChanged(faultCommit.ChangeKind);
            }

            await CleanupFailedInitializationResourcesAsync().ConfigureAwait(false);
            throw;
        }
    }

    private async Task CleanupFailedInitializationResourcesAsync()
    {
        DetachGlobalEventHubDiagnostics();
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
        await RetireGlobalConnectionBaselineAsync().ConfigureAwait(false);
        var cleanupCommit = await MutatePublicStateAsync(
            () =>
            {
                var timer = InvalidatePendingChildTaskActivity();
                ClearChildTaskActivitySummaries();
                return timer;
            },
            CancellationToken.None).ConfigureAwait(false);
        var pendingChildTaskActivityTimer = cleanupCommit.Result;
        NotifyChanged(cleanupCommit.ChangeKind);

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
        var resetChangeKind = OpenCodeSessionChangeKind.None;
        var transitionCommitted = false;
        var transitionCancellationToken = _disposeCts.Token;
        CompactRequestObserverRetirement? compactRequestObserverRetirement = null;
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

            var retiredSessionId = SessionId;
            ITimer? pendingChildTaskActivityTimer = null;
            OpenCodeGlobalEventSubscription? retiredEventSubscription = null;
            await _refreshLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                await _eventApplicationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
                try
                {
                    compactRequestObserverRetirement = RetireCompactRequestObservers();
                    var resetCommit = await MutatePublicStateAsync(
                        () =>
                        {
                        mutation.ThrowIfTerminalBoundaryCrossed();
                        cancellationToken.ThrowIfCancellationRequested();
                        transitionCommitted = true;
                        Interlocked.Increment(ref _childTaskActivityGeneration);
                        var subscription = DetachEventLoopForSessionChange();
                        ClearQueuedRefresh();
                        var timer = InvalidatePendingChildTaskActivity();
                        ClearActiveSessionState();
                        return (Subscription: subscription, Timer: timer);
                        },
                        cancellationToken).ConfigureAwait(false);
                    retiredEventSubscription = resetCommit.Result.Subscription;
                    pendingChildTaskActivityTimer = resetCommit.Result.Timer;
                    resetChangeKind |= resetCommit.ChangeKind;
                }
                finally
                {
                    _eventApplicationLock.Release();
                }

                await ClearApprovalHistoryForSessionAsync(
                    retiredSessionId,
                    transitionCancellationToken).ConfigureAwait(false);
                await RetireGlobalConnectionBaselineAsync().ConfigureAwait(false);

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

            NotifyChanged(resetChangeKind);
            await StartCatalogGlobalEventSubscriptionIfNeededAsync(transitionCancellationToken).ConfigureAwait(false);
        }
        catch when (transitionCommitted && Volatile.Read(ref _disposeStarted) == 0)
        {
            await FailCommittedNewConversationTransitionAsync().ConfigureAwait(false);
            throw;
        }
        finally
        {
            try
            {
                if (compactRequestObserverRetirement is not null)
                {
                    ReplaceCompactRequestObservers(compactRequestObserverRetirement);
                }
            }
            finally
            {
                _sessionLifecycleLock.Release();
                mutation.Dispose();
                if (compactRequestObserverRetirement is not null)
                {
                    await DrainCompactRequestObserversAsync(compactRequestObserverRetirement).ConfigureAwait(false);
                }
            }
        }
    }

    private async Task FailCommittedNewConversationTransitionAsync()
    {
        const string error = "The new-conversation reset failed after its lifecycle transition was committed.";
        await _eventApplicationLock.WaitAsync(CancellationToken.None).ConfigureAwait(false);
        try
        {
            var commit = await MutatePublicStateAsync(
                () =>
                {
                LastError = error;
                _terminalRuntimeFailure = new InvalidOperationException(error);
                Interlocked.Increment(ref _terminalGeneration);
                _mutationAdmissionCts.Cancel();
                SetState(OpenCodeSessionState.Faulted, error);
                return true;
                },
                CancellationToken.None).ConfigureAwait(false);
            NotifyChanged(commit.ChangeKind);
        }
        finally
        {
            _eventApplicationLock.Release();
        }
    }

    public async Task SubmitAsync(OpenCodePromptSubmission submission, CancellationToken cancellationToken = default)
    {
        await SubmitPromptCoreAsync(submission, activeRunFollowUp: false, cancellationToken).ConfigureAwait(false);
    }

    public async Task SubmitActiveRunPromptAsync(OpenCodePromptSubmission submission, CancellationToken cancellationToken = default)
    {
        await SubmitPromptCoreAsync(submission, activeRunFollowUp: true, cancellationToken).ConfigureAwait(false);
    }

    public bool CanSubmitActiveRunPrompt => CanSubmitActiveRunPromptFollowUpNow();

    private async Task SubmitPromptCoreAsync(OpenCodePromptSubmission submission, bool activeRunFollowUp, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        using var mutation = await EnterEventWriteMutationAsync(cancellationToken).ConfigureAwait(false);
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
        var writeAdmission = mutation.CaptureEventWriteAdmission();

        var model = submission.Model ?? GetExecutableCurrentModel();
        var agent = string.IsNullOrWhiteSpace(submission.Agent) ? GetExecutableCurrentAgent() : submission.Agent;
        var parts = BuildPromptPartPayloads(text, attachments, promptParts);

        var promptMessageId = CreateUpstreamMessageId();

        var optimisticPublication = await ApplyOptimisticSubmittedMessageAsync(
            promptMessageId,
            text,
            attachments,
            promptParts,
            model,
            agent,
            activeRunFollowUp,
            cancellationToken).ConfigureAwait(false);
        PublishCommittedProjectionChange(
            optimisticPublication.ChangeKind,
            writeAdmission.ConnectionOwnership,
            writeAdmission.SessionId);
        QueueRuntimeTerminalBoundaryCapture(
            optimisticPublication.CaptureTerminalBoundary,
            expectedEventSessionId: null,
            connectionOwnership: null,
            eventCancellationToken: _disposeCts.Token);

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

        StagedOperationReceipt? promptReceipt = null;
        var promptReceiptChangeKind = OpenCodeSessionChangeKind.None;
        var promptAdmissionRejected = false;
        try
        {
            await _stagedContextOperationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                EnsureStagedOperationAvailable(writeAdmission);
                cancellationToken.ThrowIfCancellationRequested();
                promptReceipt = BeginStagedPromptReceipt(
                    writeAdmission,
                    promptMessageId);
                var runAdmissionCommit = await MutatePublicStateAsync(
                    () =>
                    {
                        MarkRunAdmitted(promptMessageId);
                        return true;
                    },
                    cancellationToken).ConfigureAwait(false);
                promptReceiptChangeKind |= runAdmissionCommit.ChangeKind;

                try
                {
                    var statusCode = await SendAndReturnStatusAsync(
                        HttpMethod.Post,
                        $"/session/{writeAdmission.SessionId}/prompt_async",
                        body,
                        writeAdmission,
                        promptReceipt,
                        _disposeCts.Token).ConfigureAwait(false);
                    if (statusCode != HttpStatusCode.NoContent)
                    {
                        promptAdmissionRejected = true;
                        RemoveStagedReceipt(promptReceipt);
                        throw new InvalidDataException("OpenCode prompt_async did not return its exact bodyless 204 commit result.");
                    }
                    var receiptCommit = await MutatePublicStateAsync(
                        () => MarkPromptReceiptAdmitted(promptReceipt),
                        _disposeCts.Token).ConfigureAwait(false);
                    promptReceiptChangeKind |= receiptCommit.ChangeKind;
                    mutation.ThrowIfMutationOwnershipRetired();
                }
                catch (Exception ex)
                {
                    if (ex is InvalidOperationException
                        {
                            InnerException: HttpRequestException { StatusCode: not null },
                        })
                    {
                        promptAdmissionRejected = true;
                    }
                    if (!promptReceipt.Dispatched
                        || promptAdmissionRejected
                        || _disposeCts.IsCancellationRequested
                        || Volatile.Read(ref _disposeStarted) != 0)
                    {
                        RemoveStagedReceipt(promptReceipt);
                        throw;
                    }

                    MarkStagedReceiptUnknown(promptReceipt);
                    throw new PromptAdmissionOutcomeUnknownException(
                        "OpenCode prompt admission crossed the transport dispatch boundary without an exact bodyless 204; the optimistic prompt and staged receipt remain blocking pending ordinary session evidence.",
                        ex);
                }
            }
            finally
            {
                _stagedContextOperationLock.Release();
            }
            var submitCompletionChangeKind = await CompleteActiveSubmittedPromptSubmitAsync(
                promptMessageId,
                writeAdmission,
                _disposeCts.Token).ConfigureAwait(false);
            var statusApplication = await ReapplyCurrentUpstreamStatusAsync(
                _disposeCts.Token,
                writeAdmission.SessionId,
                writeAdmission.ConnectionOwnership,
                writeAdmission).ConfigureAwait(false);
            var postDispatchChangeKind = statusApplication.ChangeKind | promptReceiptChangeKind | submitCompletionChangeKind;
            if (postDispatchChangeKind != OpenCodeSessionChangeKind.None)
            {
                PublishCommittedProjectionChange(
                    postDispatchChangeKind,
                    writeAdmission.ConnectionOwnership,
                    writeAdmission.SessionId);
            }
            QueueRuntimeTerminalBoundaryCapture(
                statusApplication.CaptureTerminalBoundary,
                writeAdmission.SessionId,
                writeAdmission.ConnectionOwnership,
                eventCancellationToken: _disposeCts.Token);
            mutation.ThrowIfMutationOwnershipRetired();
        }
        catch (OperationCanceledException ex) when (cancellationToken.IsCancellationRequested)
        {
            if (promptReceipt?.Dispatched == true)
            {
                MarkStagedReceiptUnknown(promptReceipt);
                throw new PromptAdmissionOutcomeUnknownException(
                    "OpenCode prompt admission was cancelled after transport dispatch; the optimistic prompt and staged receipt remain blocking pending ordinary session evidence.",
                    ex);
            }
            if (promptReceipt is not null) RemoveStagedReceipt(promptReceipt);
            var closeKind = await CloseRunAdmissionAsync(promptMessageId, CancellationToken.None).ConfigureAwait(false);
            PublishCommittedProjectionChange(closeKind, writeAdmission.ConnectionOwnership, writeAdmission.SessionId);
            mutation.ThrowIfMutationOwnershipRetired();
            await RollBackOptimisticSubmittedMessageAsync(
                promptMessageId,
                writeAdmission,
                _disposeCts.Token).ConfigureAwait(false);
            throw;
        }
        catch (PromptAdmissionOutcomeUnknownException)
        {
            throw;
        }
        catch (OperationCanceledException ex)
        {
            if (promptReceipt?.Dispatched == true
                && !_disposeCts.IsCancellationRequested
                && Volatile.Read(ref _disposeStarted) == 0)
            {
                MarkStagedReceiptUnknown(promptReceipt);
                throw new PromptAdmissionOutcomeUnknownException(
                    "OpenCode prompt admission was interrupted after transport dispatch; the optimistic prompt and staged receipt remain blocking pending ordinary session evidence.",
                    ex);
            }
            if (promptReceipt is not null) RemoveStagedReceipt(promptReceipt);
            var closeKind = await CloseRunAdmissionAsync(promptMessageId, CancellationToken.None).ConfigureAwait(false);
            PublishCommittedProjectionChange(closeKind, writeAdmission.ConnectionOwnership, writeAdmission.SessionId);
            throw;
        }
        catch (Exception ex)
        {
            if (promptReceipt?.Dispatched == true && !promptAdmissionRejected)
            {
                MarkStagedReceiptUnknown(promptReceipt);
                throw new PromptAdmissionOutcomeUnknownException(
                    "OpenCode prompt admission failed after transport dispatch; the optimistic prompt and staged receipt remain blocking pending ordinary session evidence.",
                    ex);
            }
            if (promptReceipt is not null) RemoveStagedReceipt(promptReceipt);
            var closeKind = await CloseRunAdmissionAsync(promptMessageId, CancellationToken.None).ConfigureAwait(false);
            PublishCommittedProjectionChange(closeKind, writeAdmission.ConnectionOwnership, writeAdmission.SessionId);
            mutation.ThrowIfMutationOwnershipRetired();
            await RollBackOptimisticSubmittedMessageAsync(
                promptMessageId,
                writeAdmission,
                _disposeCts.Token).ConfigureAwait(false);
            await RecoverFromCommandFailureAsync(
                ex,
                writeAdmission,
                cancellationToken,
                terminalPromptFailure: true,
                terminalPromptMessageId: promptMessageId).ConfigureAwait(false);
            mutation.ThrowIfMutationOwnershipRetired();
            throw;
        }
    }

    public async Task StageContextAsync(OpenCodeStagedContext context, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        using var mutation = await EnterEventWriteMutationAsync(cancellationToken).ConfigureAwait(false);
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
        var writeAdmission = mutation.CaptureEventWriteAdmission();
        await _stagedContextOperationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            EnsureStagedOperationAvailable(writeAdmission);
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
            var receipt = BeginStagedMutationReceipt(
                StagedOperationKind.Stage,
                writeAdmission,
                before,
                expected);
            JsonDocument? staged;
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                staged = await SendAndReadOptionalDocumentAsync(
                    HttpMethod.Post,
                    $"/session/{writeAdmission.SessionId}/context/stage",
                    body,
                    writeAdmission,
                    receipt,
                    _disposeCts.Token).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                if (!receipt.Dispatched)
                {
                    RemoveStagedReceipt(receipt);
                    throw;
                }

                if (ex is InvalidOperationException
                    {
                        InnerException: HttpRequestException { StatusCode: HttpStatusCode.NotFound },
                    })
                {
                    RemoveStagedReceipt(receipt);
                    var unsupportedCommit = await MutatePublicStateAsync(
                        () =>
                        {
                            EnsureEventWriteResponseOwnership(writeAdmission);
                            MarkStagedContextRouteUnsupported();
                            return true;
                        },
                        _disposeCts.Token).ConfigureAwait(false);
                    PublishCommittedProjectionChange(
                        unsupportedCommit.ChangeKind,
                        writeAdmission.ConnectionOwnership,
                        writeAdmission.SessionId);
                    throw new NotSupportedException("The active OpenCode runtime does not expose staged context staging.", ex);
                }

                MarkStagedReceiptUnknown(receipt);
                throw new StagedMutationOutcomeUnknownException(
                    "The staged-context mutation crossed the transport dispatch boundary without an exact response; later staged mutation and manual prompt admission remain blocked pending ordinary baseline evidence.",
                    ex);
            }
            using (staged)
            {
                if (staged is null)
                {
                    MarkStagedReceiptUnknown(receipt);
                    throw new StagedMutationOutcomeUnknownException(
                        "The staged-context route returned no exact item after transport dispatch; ordinary baseline evidence is required before later staged mutation or manual prompt admission.");
                }

                StagedContextMeasurement returnedItem;
                try
                {
                    returnedItem = ParseStagedContextItem(staged.RootElement, contextId, requireCurrentSession: true);
                }
                catch (InvalidDataException)
                {
                    MarkStagedReceiptUnknown(receipt);
                    throw new StagedMutationOutcomeUnknownException(
                        "The staged-context response did not identify the exact preallocated item; ordinary baseline evidence is required before later staged mutation or manual prompt admission.");
                }

                if (returnedItem != expectedItem)
                {
                    MarkStagedReceiptUnknown(receipt);
                    throw new StagedMutationOutcomeUnknownException(
                        "The staged-context response did not match the exact preallocated item profile; ordinary baseline evidence is required before later staged mutation or manual prompt admission.");
                }

                try
                {
                    mutation.ThrowIfMutationOwnershipRetired();
                }
                catch (Exception ex)
                {
                    MarkStagedReceiptUnknown(receipt);
                    throw new StagedMutationOutcomeUnknownException(
                        "The staged-context response could not be applied under its original ownership; ordinary baseline evidence is required before later staged mutation or manual prompt admission.",
                        ex);
                }
                var commit = await MutatePublicStateAsync(
                    () =>
                    {
                        EnsureEventWriteResponseOwnership(writeAdmission);
                        ApplyExactStagedMutation(receipt, expected);
                        MarkStagedContextRouteSupported();
                        return true;
                    },
                    _disposeCts.Token).ConfigureAwait(false);
                PublishCommittedProjectionChange(
                    commit.ChangeKind,
                    writeAdmission.ConnectionOwnership,
                    writeAdmission.SessionId);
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
        using var mutation = await EnterEventWriteMutationAsync(cancellationToken).ConfigureAwait(false);
        EnsureActiveSession();
        var writeAdmission = mutation.CaptureEventWriteAdmission();
        await _stagedContextOperationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            EnsureStagedOperationAvailable(writeAdmission);
            var path = string.IsNullOrWhiteSpace(contextId)
                ? $"/session/{writeAdmission.SessionId}/context/stage"
                : $"/session/{writeAdmission.SessionId}/context/stage/{Uri.EscapeDataString(contextId)}";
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
            var receipt = BeginStagedMutationReceipt(
                StagedOperationKind.Clear,
                writeAdmission,
                before,
                expected);

            HttpStatusCode status;
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                status = await SendAndReturnStatusAsync(
                    HttpMethod.Delete,
                    path,
                    null,
                    writeAdmission,
                    receipt,
                    _disposeCts.Token).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                if (!receipt.Dispatched)
                {
                    RemoveStagedReceipt(receipt);
                    throw;
                }

                if (ex is InvalidOperationException
                    {
                        InnerException: HttpRequestException { StatusCode: HttpStatusCode.NotFound },
                    })
                {
                    RemoveStagedReceipt(receipt);
                    var unsupportedCommit = await MutatePublicStateAsync(
                        () =>
                        {
                            EnsureEventWriteResponseOwnership(writeAdmission);
                            MarkStagedContextRouteUnsupported();
                            return true;
                        },
                        _disposeCts.Token).ConfigureAwait(false);
                    PublishCommittedProjectionChange(
                        unsupportedCommit.ChangeKind,
                        writeAdmission.ConnectionOwnership,
                        writeAdmission.SessionId);
                    throw new NotSupportedException("The active OpenCode runtime does not expose staged context staging.", ex);
                }

                MarkStagedReceiptUnknown(receipt);
                throw new StagedMutationOutcomeUnknownException(
                    "The staged-context clear crossed the transport dispatch boundary without an exact bodyless 204; later staged mutation and manual prompt admission remain blocked pending ordinary baseline evidence.",
                    ex);
            }
            if (status != HttpStatusCode.NoContent)
            {
                MarkStagedReceiptUnknown(receipt);
                throw new StagedMutationOutcomeUnknownException(
                    "The staged-context clear route did not return its exact bodyless 204 result; ordinary baseline evidence is required before later staged mutation or manual prompt admission.");
            }

            try
            {
                mutation.ThrowIfMutationOwnershipRetired();
            }
            catch (Exception ex)
            {
                MarkStagedReceiptUnknown(receipt);
                throw new StagedMutationOutcomeUnknownException(
                    "The staged-context clear response could not be applied under its original ownership; ordinary baseline evidence is required before later staged mutation or manual prompt admission.",
                    ex);
            }
            var commit = await MutatePublicStateAsync(
                () =>
                {
                    EnsureEventWriteResponseOwnership(writeAdmission);
                    ApplyExactStagedMutation(receipt, expected);
                    MarkStagedContextRouteSupported();
                    return true;
                },
                _disposeCts.Token).ConfigureAwait(false);
            PublishCommittedProjectionChange(
                commit.ChangeKind,
                writeAdmission.ConnectionOwnership,
                writeAdmission.SessionId);
        }
        finally
        {
            _stagedContextOperationLock.Release();
        }
    }

    public async Task AppendVisibleContextAsync(OpenCodeVisibleContext context, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        using var mutation = await EnterEventWriteMutationAsync(cancellationToken).ConfigureAwait(false);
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
        var writeAdmission = mutation.CaptureEventWriteAdmission();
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
            $"/session/{writeAdmission.SessionId}/message",
            SingleMessageBodyLimitBytes,
            body,
            writeAdmission,
            _disposeCts.Token).ConfigureAwait(false);
        if (document is null)
        {
            await ApplyVisibleContextRouteStateAsync(
                OpenCodeRuntimeRouteSupport.Unsupported,
                writeAdmission.SessionId,
                writeAdmission.ConnectionOwnership,
                writeAdmission,
                _disposeCts.Token).ConfigureAwait(false);
            mutation.ThrowIfMutationOwnershipRetired();
            throw new NotSupportedException("The active OpenCode runtime does not expose visible context history append.");
        }

        mutation.ThrowIfMutationOwnershipRetired();
        await ApplyReturnedMessageAsync(
            document.RootElement,
            writeAdmission.SessionId,
            writeAdmission.ConnectionOwnership,
            writeAdmission,
            _disposeCts.Token).ConfigureAwait(false);
        mutation.ThrowIfMutationOwnershipRetired();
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
            return new Dictionary<string, StagedContextMeasurement>(
                _stagedContextCoordinator.Confirmed,
                StringComparer.Ordinal);
        }
    }

    private Dictionary<string, StagedContextMeasurement> AvailableStagedContextsLocked()
    {
        var available = new Dictionary<string, StagedContextMeasurement>(
            _stagedContextCoordinator.Confirmed,
            StringComparer.Ordinal);
        foreach (var receipt in _stagedContextCoordinator.Receipts.Where(static receipt => receipt.Kind == StagedOperationKind.Prompt))
        {
            foreach (var pair in receipt.Captured)
            {
                available.TryAdd(pair.Key, pair.Value);
            }
        }
        return available;
    }

    private void EnsureStagedOperationAvailable(RuntimeEventWriteAdmission writeAdmission)
    {
        lock (_stagedContextSync)
        {
            if (_stagedContextCoordinator.SessionId is null)
            {
                _stagedContextCoordinator.SessionId = writeAdmission.SessionId;
                _stagedContextCoordinator.LifetimeGeneration = _refreshGeneration;
            }
            else if (!string.Equals(_stagedContextCoordinator.SessionId, writeAdmission.SessionId, StringComparison.Ordinal)
                     || _stagedContextCoordinator.LifetimeGeneration != _refreshGeneration)
            {
                throw new InvalidOperationException("The staged-context coordinator belongs to a different active session lifetime.");
            }

            if (_stagedContextCoordinator.Receipts.Count > 0)
            {
                throw new InvalidOperationException("A staged-context operation is awaiting definitive ordinary session evidence; later staged mutation and manual prompt admission remain blocked.");
            }
        }
    }

    private StagedOperationReceipt BeginStagedPromptReceipt(
        RuntimeEventWriteAdmission writeAdmission,
        string promptMessageId)
    {
        lock (_stagedContextSync)
        {
            var receipt = new StagedOperationReceipt(
                StagedOperationKind.Prompt,
                writeAdmission.SessionId,
                _refreshGeneration,
                ++_stagedContextCoordinator.EvidenceSequence,
                writeAdmission.ConnectionOwnership,
                promptMessageId,
                AvailableStagedContextsLocked(),
                before: null,
                expected: null);
            _stagedContextCoordinator.Receipts.Add(receipt);
            return receipt;
        }
    }

    private StagedOperationReceipt BeginStagedMutationReceipt(
        StagedOperationKind kind,
        RuntimeEventWriteAdmission writeAdmission,
        IReadOnlyDictionary<string, StagedContextMeasurement> before,
        IReadOnlyDictionary<string, StagedContextMeasurement> expected)
    {
        lock (_stagedContextSync)
        {
            var receipt = new StagedOperationReceipt(
                kind,
                writeAdmission.SessionId,
                _refreshGeneration,
                ++_stagedContextCoordinator.EvidenceSequence,
                writeAdmission.ConnectionOwnership,
                promptMessageId: null,
                captured: new Dictionary<string, StagedContextMeasurement>(StringComparer.Ordinal),
                before,
                expected);
            _stagedContextCoordinator.Receipts.Add(receipt);
            return receipt;
        }
    }

    private bool MarkPromptReceiptAdmitted(StagedOperationReceipt receipt)
    {
        lock (_stagedContextSync)
        {
            if (!_stagedContextCoordinator.Receipts.Contains(receipt)) return false;
            receipt.Phase = StagedReceiptPhase.AdmittedAwaitingConversion;
            return TrySettleStagedReceiptLocked(receipt);
        }
    }

    private void MarkStagedReceiptUnknown(StagedOperationReceipt receipt)
    {
        lock (_stagedContextSync)
        {
            if (!_stagedContextCoordinator.Receipts.Contains(receipt)) return;
            if (receipt.Phase != StagedReceiptPhase.AdmittedAwaitingConversion)
            {
                receipt.Phase = StagedReceiptPhase.Unknown;
            }
        }
    }

    private void ApplyExactStagedMutation(
        StagedOperationReceipt receipt,
        IReadOnlyDictionary<string, StagedContextMeasurement> expected)
    {
        lock (_stagedContextSync)
        {
            if (!_stagedContextCoordinator.Receipts.Remove(receipt)) return;
            _stagedContextCoordinator.Confirmed.Clear();
            foreach (var pair in expected)
            {
                _stagedContextCoordinator.Confirmed[pair.Key] = pair.Value;
            }
        }
    }

    private void RemoveStagedReceipt(StagedOperationReceipt receipt)
    {
        lock (_stagedContextSync)
        {
            _stagedContextCoordinator.Receipts.Remove(receipt);
        }
    }

    private bool HasStagedReceipts()
    {
        lock (_stagedContextSync)
        {
            return _stagedContextCoordinator.Receipts.Count > 0;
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
            resultingBytes = AvailableStagedContextsLocked().Values.Sum(static context => context.ByteCount)
                              + itemBytes
                              + 256L * (AvailableStagedContextsLocked().Count + 1);
        }

        if (itemBytes > 512 * 1024 || resultingBytes > 512 * 1024)
        {
            throw new InvalidDataException("The staged context or resulting staged set exceeds the safe metadata profile.");
        }
    }

    private async Task ReconcileStagedContextsAsync(
        CancellationToken cancellationToken,
        RuntimeEventWriteAdmission? writeAdmission = null,
        RuntimeEventConnectionOwnership? evidenceOwnership = null)
    {
        using var document = await SendAndReadOptionalDocumentAsync(
            HttpMethod.Get,
            $"/session/{SessionId}/context/stage",
            null,
            cancellationToken).ConfigureAwait(false);
        if (document is null)
        {
            var unsupportedCommit = await MutatePublicStateAsync(
                () =>
                {
                    EnsureEventWriteResponseOwnership(writeAdmission);
                    MarkStagedContextRouteUnsupported();
                    return true;
                },
                cancellationToken).ConfigureAwait(false);
            if (writeAdmission is { } unsupportedAdmission)
            {
                PublishCommittedProjectionChange(
                    unsupportedCommit.ChangeKind,
                    unsupportedAdmission.ConnectionOwnership,
                    unsupportedAdmission.SessionId);
            }
            else if (evidenceOwnership is { } unsupportedEvidenceOwnership)
            {
                PublishCommittedProjectionChange(
                    unsupportedCommit.ChangeKind,
                    unsupportedEvidenceOwnership,
                    SessionId);
            }
            else
            {
                NotifyChanged(unsupportedCommit.ChangeKind);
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

            reconciled[id] = ParseStagedContextItem(item, id, requireCurrentSession: true);
        }

        var commit = await MutatePublicStateAsync(
            () =>
            {
            lock (_stagedContextSync)
            {
            EnsureEventWriteResponseOwnership(writeAdmission);
            if (evidenceOwnership is { } ownership)
            {
                EnsureCurrentEventConnectionOwnership(SessionId, ownership);
            }
            var evidenceLifetime = _refreshGeneration;
            if (_stagedContextCoordinator.SessionId is null)
            {
                _stagedContextCoordinator.SessionId = SessionId;
                _stagedContextCoordinator.LifetimeGeneration = evidenceLifetime;
            }
            if (!string.Equals(_stagedContextCoordinator.SessionId, SessionId, StringComparison.Ordinal)
                || _stagedContextCoordinator.LifetimeGeneration != evidenceLifetime)
            {
                return false;
            }
            _stagedContextCoordinator.Confirmed.Clear();
            foreach (var pair in reconciled)
            {
                _stagedContextCoordinator.Confirmed[pair.Key] = pair.Value;
            }
            _stagedContextCoordinator.LastListEvidenceSequence = ++_stagedContextCoordinator.EvidenceSequence;
            foreach (var receipt in _stagedContextCoordinator.Receipts.ToArray())
            {
                _ = TrySettleStagedReceiptLocked(receipt);
            }
            }
            EnsureEventWriteResponseOwnership(writeAdmission);
            MarkStagedContextRouteSupported();
            return true;
            },
            cancellationToken).ConfigureAwait(false);
        if (writeAdmission is { } admission)
        {
            PublishCommittedProjectionChange(
                commit.ChangeKind,
                admission.ConnectionOwnership,
                admission.SessionId);
        }
        else if (evidenceOwnership is { } committedEvidenceOwnership)
        {
            PublishCommittedProjectionChange(
                commit.ChangeKind,
                committedEvidenceOwnership,
                SessionId);
        }
        else
        {
            NotifyChanged(commit.ChangeKind);
        }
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

    private async Task<OpenCodeSessionChangeKind> ObserveStagedPromptMessageEvidenceAsync(
        CancellationToken cancellationToken,
        RuntimeEventConnectionOwnership connectionOwnership,
        JsonElement? authoritativeMessageInfo = null)
    {
        StagedOperationReceipt? receipt;
        lock (_stagedContextSync)
        {
            receipt = _stagedContextCoordinator.Receipts.SingleOrDefault(static candidate => candidate.Kind == StagedOperationKind.Prompt);
        }
        if (receipt is null
            || receipt.PromptMessageId is null
            || authoritativeMessageInfo is not { ValueKind: JsonValueKind.Object } authoritativeInfo
            || !string.Equals(GetOptionalString(authoritativeInfo, "id"), receipt.PromptMessageId, StringComparison.Ordinal))
        {
            return OpenCodeSessionChangeKind.None;
        }

        var commit = await MutatePublicStateAsync(
            () =>
            {
            lock (_stagedContextSync)
            {
                if (!_stagedContextCoordinator.Receipts.Contains(receipt)
                    || !IsAuthoritativeStagedReceiptEvidenceLocked(receipt, connectionOwnership))
                {
                    return false;
                }
                if (!string.Equals(GetOptionalString(authoritativeInfo, "sessionID"), receipt.SessionId, StringComparison.Ordinal)
                    || !string.Equals(GetOptionalString(authoritativeInfo, "role"), "user", StringComparison.Ordinal))
                {
                    receipt.EvidenceContradictory = true;
                    return false;
                }
                receipt.MessageEvidenceSequence ??= ++_stagedContextCoordinator.EvidenceSequence;
                if (receipt.Phase == StagedReceiptPhase.Unknown)
                {
                    receipt.Phase = StagedReceiptPhase.AdmittedAwaitingConversion;
                }
                return TrySettleStagedReceiptLocked(receipt);
            }
            },
            cancellationToken).ConfigureAwait(false);
        return commit.ChangeKind;
    }

    private bool ObserveAuthoritativeStagedPromptBaselineLocked(
        IReadOnlyList<OpenCodeMessage> authoritativeMessages,
        RuntimeEventConnectionOwnership connectionOwnership)
    {
        lock (_stagedContextSync)
        {
            var receipt = _stagedContextCoordinator.Receipts.SingleOrDefault(static candidate => candidate.Kind == StagedOperationKind.Prompt);
            if (receipt is null
                || receipt.PromptMessageId is null
                || !IsAuthoritativeStagedReceiptEvidenceLocked(receipt, connectionOwnership))
            {
                return false;
            }

            var promptMatches = authoritativeMessages
                .Where(message => string.Equals(message.Id, receipt.PromptMessageId, StringComparison.Ordinal))
                .ToArray();
            if (promptMatches.Length > 0
                && (promptMatches.Length != 1
                    || promptMatches[0].Role != OpenCodeMessageRole.User))
            {
                receipt.EvidenceContradictory = true;
                return false;
            }
            if (promptMatches.Length != 1)
            {
                return false;
            }

            receipt.MessageEvidenceSequence ??= ++_stagedContextCoordinator.EvidenceSequence;
            var assistantMatches = authoritativeMessages
                .Where(message => message.Role == OpenCodeMessageRole.Assistant
                    && string.Equals(message.Metadata.ParentMessageId, receipt.PromptMessageId, StringComparison.Ordinal)
                    && !message.Metadata.IsSummaryMessage
                    && message.Metadata.CompletedAt is null)
                .ToArray();
            if (assistantMatches.Length > 1)
            {
                receipt.EvidenceContradictory = true;
            }
            else if (assistantMatches.Length == 1)
            {
                if (receipt.AssistantCandidateId is null)
                {
                    receipt.AssistantCandidateId = assistantMatches[0].Id;
                    receipt.AssistantEvidenceSequence = ++_stagedContextCoordinator.EvidenceSequence;
                }
                else if (!string.Equals(receipt.AssistantCandidateId, assistantMatches[0].Id, StringComparison.Ordinal))
                {
                    receipt.EvidenceContradictory = true;
                }
            }
            if (receipt.Phase == StagedReceiptPhase.Unknown)
            {
                receipt.Phase = StagedReceiptPhase.AdmittedAwaitingConversion;
            }
            return TrySettleStagedReceiptLocked(receipt);
        }
    }

    private void ObserveStagedAssistantCandidate(
        JsonElement properties,
        RuntimeEventConnectionOwnership connectionOwnership)
    {
        if (!properties.TryGetProperty("info", out var info)
            || info.ValueKind != JsonValueKind.Object
            || !string.Equals(GetOptionalString(info, "role"), "assistant", StringComparison.Ordinal)
            || !string.Equals(GetOptionalString(info, "sessionID"), SessionId, StringComparison.Ordinal)
            || GetOptionalString(info, "parentID") is not { Length: > 0 } parentId
            || info.TryGetProperty("summary", out var summary) && summary.ValueKind == JsonValueKind.True
            || info.TryGetProperty("time", out var time) && time.ValueKind == JsonValueKind.Object && time.TryGetProperty("completed", out _))
        {
            return;
        }

        var candidateId = GetOptionalString(info, "id");
        if (candidateId is null) return;
        lock (_stagedContextSync)
        {
            var receipt = _stagedContextCoordinator.Receipts.SingleOrDefault(candidate =>
                candidate.Kind == StagedOperationKind.Prompt
                && string.Equals(candidate.PromptMessageId, parentId, StringComparison.Ordinal)
                && IsAuthoritativeStagedReceiptEvidenceLocked(candidate, connectionOwnership));
            if (receipt is null) return;
            if (receipt.AssistantCandidateId is null)
            {
                receipt.AssistantCandidateId = candidateId;
                receipt.AssistantEvidenceSequence = ++_stagedContextCoordinator.EvidenceSequence;
                return;
            }
            if (!string.Equals(receipt.AssistantCandidateId, candidateId, StringComparison.Ordinal))
            {
                receipt.EvidenceContradictory = true;
            }
        }
    }

    private bool TryConfirmStagedContextConsumedOnProcessorBusy(
        RuntimeEventConnectionOwnership connectionOwnership)
    {
        lock (_stagedContextSync)
        {
            var busySequence = ++_stagedContextCoordinator.EvidenceSequence;
            var receipt = _stagedContextCoordinator.Receipts.SingleOrDefault(static candidate => candidate.Kind == StagedOperationKind.Prompt);
            if (receipt is null
                || !IsAuthoritativeStagedReceiptEvidenceLocked(receipt, connectionOwnership)
                || receipt.EvidenceContradictory)
            {
                return false;
            }
            receipt.BusyEvidenceSequence = busySequence;
            return TrySettleStagedReceiptLocked(receipt);
        }
    }

    private bool TrySettleStagedReceiptLocked(StagedOperationReceipt receipt)
    {
        if (receipt.Phase == StagedReceiptPhase.Dispatching) return false;
        if (receipt.Kind is StagedOperationKind.Stage or StagedOperationKind.Clear)
        {
            if (receipt.Phase != StagedReceiptPhase.Unknown
                || receipt.Before is null
                || receipt.Expected is null
                || _stagedContextCoordinator.LastListEvidenceSequence <= receipt.OperationSequence)
            {
                return false;
            }
            if (StagedContextSetsEqual(_stagedContextCoordinator.Confirmed, receipt.Before)
                || StagedContextSetsEqual(_stagedContextCoordinator.Confirmed, receipt.Expected))
            {
                _stagedContextCoordinator.Receipts.Remove(receipt);
                return true;
            }
            return false;
        }
        if (receipt.Captured.Count == 0
            && receipt.Phase == StagedReceiptPhase.AdmittedAwaitingConversion)
        {
            _stagedContextCoordinator.Receipts.Remove(receipt);
            return true;
        }
        if (receipt.EvidenceContradictory
            || receipt.MessageEvidenceSequence is not { } messageSequence
            || receipt.AssistantEvidenceSequence is not { } assistantSequence
            || receipt.BusyEvidenceSequence is not { } busySequence
            || receipt.OperationSequence >= messageSequence
            || messageSequence >= assistantSequence
            || assistantSequence >= busySequence)
        {
            return false;
        }
        RemoveCapturedStagedContextsLocked(receipt);
        _stagedContextCoordinator.Receipts.Remove(receipt);
        return true;
    }

    private void SettleStagedPromptReceiptOnTerminalRunEvidence(
        RuntimeEventConnectionOwnership connectionOwnership)
    {
        lock (_stagedContextSync)
        {
            var receipt = _stagedContextCoordinator.Receipts.SingleOrDefault(candidate =>
                candidate.Kind == StagedOperationKind.Prompt
                && candidate.Phase != StagedReceiptPhase.Dispatching
                && string.Equals(candidate.PromptMessageId, _terminalPromptMessageId, StringComparison.Ordinal)
                && IsAuthoritativeStagedReceiptEvidenceLocked(candidate, connectionOwnership));
            if (receipt is null)
            {
                return;
            }

            RemoveCapturedStagedContextsLocked(receipt);
            _stagedContextCoordinator.Receipts.Remove(receipt);
        }
    }

    private void RemoveCapturedStagedContextsLocked(StagedOperationReceipt receipt)
    {
        foreach (var contextId in receipt.Captured.Keys)
        {
            _stagedContextCoordinator.Confirmed.Remove(contextId);
        }
    }

    private bool IsAuthoritativeStagedReceiptEvidenceLocked(
        StagedOperationReceipt receipt,
        RuntimeEventConnectionOwnership evidenceOwnership) =>
        string.Equals(receipt.SessionId, SessionId, StringComparison.Ordinal)
        && receipt.LifetimeGeneration == _refreshGeneration
        && receipt.ConnectionOwnership.EventLoopGeneration == evidenceOwnership.EventLoopGeneration;

    private static bool StagedContextSetsEqual(
        IReadOnlyDictionary<string, StagedContextMeasurement> left,
        IReadOnlyDictionary<string, StagedContextMeasurement> right) =>
        left.Count == right.Count
        && left.All(pair => right.TryGetValue(pair.Key, out var candidate) && pair.Value == candidate);

    private void ClearTrackedStagedContexts()
    {
        lock (_stagedContextSync)
        {
            _stagedContextCoordinator.Clear();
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

    private async Task SendRuntimeCommandAsync(
        string path,
        object body,
        RuntimeEventWriteAdmission writeAdmission,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var operationMessageId = CreateUpstreamMessageId();
        var admissionCommit = await MutatePublicStateAsync(
            () =>
            {
                EnsureEventWriteResponseOwnership(writeAdmission);
                MarkRunAdmitted(operationMessageId);
                return true;
            },
            cancellationToken).ConfigureAwait(false);
        PublishCommittedProjectionChange(
            admissionCommit.ChangeKind,
            writeAdmission.ConnectionOwnership,
            writeAdmission.SessionId);

        try
        {
            await SendAsync(HttpMethod.Post, path, body, writeAdmission, _disposeCts.Token).ConfigureAwait(false);
            EnsureEventWriteResponseOwnership(writeAdmission);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            EnsureEventWriteResponseOwnership(writeAdmission);
            var closeKind = await CloseRunAdmissionAsync(operationMessageId, CancellationToken.None).ConfigureAwait(false);
            PublishCommittedProjectionChange(closeKind, writeAdmission.ConnectionOwnership, writeAdmission.SessionId);
            await RecoverFromCommandFailureAsync(
                ex,
                writeAdmission,
                cancellationToken).ConfigureAwait(false);
            EnsureEventWriteResponseOwnership(writeAdmission);
            throw;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            EnsureEventWriteResponseOwnership(writeAdmission);
            var closeKind = await CloseRunAdmissionAsync(operationMessageId, CancellationToken.None).ConfigureAwait(false);
            PublishCommittedProjectionChange(closeKind, writeAdmission.ConnectionOwnership, writeAdmission.SessionId);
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

    private async Task<TranscriptMutationPublication> ApplyOptimisticSubmittedMessageAsync(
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

        var commit = await MutatePublicStateAsync(
            () =>
            {
            EnsureInitialized();
            if (activeRunFollowUp && !CanSubmitActiveRunPromptFollowUpNow())
            {
                throw new InvalidOperationException($"Active-run follow-up is not allowed while the OpenCode session is '{State}'.");
            }

            var staleOptimisticMessageId = _latestSubmittedPromptMessageId;
            var staleProvisionalMessageId = _activePendingSubmittedPromptProvisionalMessageId;
            var cancelledPromptMessageId = _cancelledPromptMessageId;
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

            if (!string.IsNullOrWhiteSpace(staleProvisionalMessageId))
            {
                _activePendingSubmittedPromptPreexistingMessageIds.Add(staleProvisionalMessageId);
            }

            if (!string.IsNullOrWhiteSpace(staleOptimisticMessageId))
            {
                _activePendingSubmittedPromptPreexistingMessageIds.Add(staleOptimisticMessageId);
            }

            if (!string.IsNullOrWhiteSpace(cancelledPromptMessageId))
            {
                _activePendingSubmittedPromptPreexistingMessageIds.Add(cancelledPromptMessageId);
            }

            _activeSubmittedPromptTurn = new SubmittedPromptTurnState(
                ++_submittedPromptGeneration,
                messageId,
                parts);

            _liveMessages = UpsertLiveMessage(_liveMessages, message);
            _livePartIdsByMessageId[messageId] = Enumerable.Range(0, parts.Count)
                .Select(index => index.ToString(CultureInfo.InvariantCulture))
                .ToList();
            MarkLiveMessageUpdated(messageId);
            _optimisticRollbackMessageIds.Add(messageId);
            return ApplyLiveTranscriptMutation();
            },
            cancellationToken).ConfigureAwait(false);
        return new TranscriptMutationPublication(
            commit.ChangeKind | commit.Result.ChangeKind,
            commit.Result.CaptureTerminalBoundary);
    }

    private async Task RollBackOptimisticSubmittedMessageAsync(
        string messageId,
        RuntimeEventWriteAdmission writeAdmission,
        CancellationToken cancellationToken)
    {
        var commit = await MutatePublicStateAsync(
            () =>
            {
            EnsureEventWriteResponseOwnership(writeAdmission);
            var pendingPublication = default(TranscriptMutationPublication);
            if (!_optimisticRollbackMessageIds.Remove(messageId))
            {
                if (TryClearActiveSubmittedPromptSubmitHandoff(messageId))
                {
                }
                else if (IsCoalescedSubmittedPromptRollbackMiss(messageId)
                    && TryRecomputeSubmittedPromptHandoffState())
                {
                }
            }
            else
            {
                ClearLiveMessageUpdateState(messageId);
                _activePendingSubmittedPromptPreexistingMessageIds.Clear();
                ClearActivePendingSubmittedPromptProvisionalAlias();
                ClearActiveSubmittedPromptTurn(messageId);
                var messages = _liveMessages.ToList();
                if (messages.RemoveAll(message => string.Equals(message.Id, messageId, StringComparison.Ordinal)) > 0)
                {
                    _liveMessages = messages.ToReadOnly();
                    _livePartIdsByMessageId.Remove(messageId);
                    pendingPublication = ApplyLiveTranscriptMutation();
                    MarkLiveMessageRemoved(messageId);
                }

                if (TryRecomputeSubmittedPromptHandoffState())
                {
                }
            }
            return pendingPublication;
            },
            cancellationToken).ConfigureAwait(false);
        var changeKind = commit.ChangeKind | commit.Result.ChangeKind;
        var captureTerminalBoundary = commit.Result.CaptureTerminalBoundary;

        if (changeKind != OpenCodeSessionChangeKind.None)
        {
            PublishCommittedProjectionChange(changeKind, writeAdmission.ConnectionOwnership, writeAdmission.SessionId);
        }
        QueueRuntimeTerminalBoundaryCapture(
            captureTerminalBoundary,
            writeAdmission.SessionId,
            writeAdmission.ConnectionOwnership,
            eventCancellationToken: cancellationToken);
    }

    private async Task ApplyRuntimeTerminalPromptFailureAsync(
        string? rawText,
        RuntimePromptTerminalKind kind,
        bool setLastError,
        CancellationToken cancellationToken,
        string? requiredPromptMessageId = null,
        bool deferPersistence = false,
        string? expectedEventSessionId = null,
        RuntimeEventConnectionOwnership? connectionOwnership = null,
        RuntimeEventWriteAdmission? responseWriteAdmission = null)
    {
        var safeText = kind == RuntimePromptTerminalKind.Interrupted
            ? NormalizeRuntimeOwnedErrorText(rawText ?? "Previous run did not finish.")
            : NormalizeRuntimeOwnedErrorText(rawText);
        var transcriptChanged = false;
        var commit = await MutatePublicStateAsync(
            () =>
            {
            EnsureEventWriteResponseOwnership(responseWriteAdmission);
            if (expectedEventSessionId is not null && connectionOwnership is { } ownership)
            {
                EnsureCurrentEventConnectionOwnership(expectedEventSessionId, ownership);
            }
            var captureTerminalBoundary = false;
            var pendingChangeKind = OpenCodeSessionChangeKind.None;
            if (setLastError)
            {
                LastError = safeText;
            }

            _upstreamBusy = false;
            _retryAttempt = null;
            _retryMessage = null;

            if (TryAppendRuntimeTerminalPromptMessage(
                    safeText,
                    kind,
                    out _,
                    requiredPromptMessageId) == RuntimeTerminalPromptAppendResult.Appended)
            {
                transcriptChanged = true;
                var mutationPublication = ApplyLiveTranscriptMutation(
                    expectedEventSessionId,
                    connectionOwnership);
                pendingChangeKind |= mutationPublication.ChangeKind;
                captureTerminalBoundary |= mutationPublication.CaptureTerminalBoundary;
            }

            ApplyStatus(
                IdleStatus,
                out _,
                out var statusCaptureTerminalBoundary,
                expectedEventSessionId,
                connectionOwnership,
                interruptedRequiredPromptMessageId: requiredPromptMessageId);
            captureTerminalBoundary |= statusCaptureTerminalBoundary;
            var pendingPublication = DrainPendingStreamingDeltaPublication(expectedEventSessionId, connectionOwnership);
            pendingChangeKind |= pendingPublication.ChangeKind;
            captureTerminalBoundary |= pendingPublication.CaptureTerminalBoundary;
            return new TranscriptMutationPublication(pendingChangeKind, captureTerminalBoundary);
            },
            cancellationToken).ConfigureAwait(false);
        var changeKind = commit.ChangeKind | commit.Result.ChangeKind;
        var captureTerminalBoundary = commit.Result.CaptureTerminalBoundary;

        if (changeKind != OpenCodeSessionChangeKind.None)
        {
            if (expectedEventSessionId is not null && connectionOwnership is { } ownership)
            {
                PublishCommittedProjectionChange(changeKind, ownership, expectedEventSessionId);
            }
            else
            {
                NotifyChanged(changeKind);
            }
        }

        if (deferPersistence)
        {
            QueueRuntimeTerminalBoundaryCapture(
                transcriptChanged || captureTerminalBoundary,
                expectedEventSessionId,
                connectionOwnership,
                cancellationToken);
            return;
        }

        if (transcriptChanged || captureTerminalBoundary)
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

    private void QueueRuntimeTerminalBoundaryCapture(
        bool captureRecoverableBoundary,
        string? expectedEventSessionId = null,
        RuntimeEventConnectionOwnership? connectionOwnership = null,
        CancellationToken eventCancellationToken = default)
    {
        if (!captureRecoverableBoundary)
        {
            return;
        }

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

                if (!_disposed
                    && !eventCancellationToken.IsCancellationRequested
                    && (expectedEventSessionId is null
                        || connectionOwnership is not { } ownership
                        || IsCurrentEventConnectionOwnership(expectedEventSessionId, ownership)))
                {
                    await CaptureRecoverableBoundaryAsync(
                        eventCancellationToken,
                        expectedEventSessionId,
                        connectionOwnership).ConfigureAwait(false);
                }
            });
        }
    }

    internal async Task DrainEventPersistenceForTestingAsync()
    {
        Task persistenceTask;
        await _eventApplicationLock.WaitAsync().ConfigureAwait(false);
        try
        {
            lock (_eventPersistenceSync)
            {
                persistenceTask = _eventPersistenceTask;
            }
        }
        finally
        {
            _eventApplicationLock.Release();
        }

        await persistenceTask.ConfigureAwait(false);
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

                RuntimeEventConnectionOwnership? notificationOwnership = expectation.EventLoopGeneration is { } eventLoopGeneration
                    && expectation.ConnectionEpoch is { } connectionEpoch
                        ? new RuntimeEventConnectionOwnership(eventLoopGeneration, connectionEpoch)
                        : null;
                if (!await TryLatchTerminalBoundaryFailureAsync(
                        expectedSessionId,
                        error,
                        activeSessionDeleted: false,
                        expectation: expectation,
                        terminalIntentAlreadyRegistered: true,
                        notificationOwnership: notificationOwnership,
                        closeEventLoop: true).ConfigureAwait(false))
                {
                    return;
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
        if (_liveMessages.Any(message => string.Equals(message.Id, messageId, StringComparison.Ordinal))
            || _localPresentationMessages.Any(message => string.Equals(message.Id, messageId, StringComparison.Ordinal)))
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

        _localPresentationMessages = UpsertLiveMessage(_localPresentationMessages, message);
        terminalPromptMessageToPersist = message;
        var terminalMatchesTrackedPrompt = string.Equals(_latestSubmittedPromptMessageId, latestUser.Id, StringComparison.Ordinal)
            || _activeSubmittedPromptTurn?.MatchesMessageId(latestUser.Id) == true;
        _optimisticRollbackMessageIds.Remove(latestUser.Id);
        ClearLiveMessageUpdateState(latestUser.Id);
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
        using var mutation = await EnterEventWriteMutationAsync(cancellationToken).ConfigureAwait(false);
        EnsureActiveSession();
        var writeAdmission = mutation.CaptureEventWriteAdmission();

        cancellationToken.ThrowIfCancellationRequested();
        var cancellingCommit = await MutatePublicStateAsync(
            () =>
            {
                EnsureEventWriteResponseOwnership(writeAdmission);
                SetState(OpenCodeSessionState.Cancelling, "Cancelling...");
                return true;
            },
            cancellationToken).ConfigureAwait(false);
        PublishCommittedProjectionChange(
            cancellingCommit.ChangeKind,
            writeAdmission.ConnectionOwnership,
            writeAdmission.SessionId);
        try
        {
            var cancellationChangeKind = await MarkLatestSubmittedPromptCancelledAsync(CancellationToken.None).ConfigureAwait(false);
            PublishCommittedProjectionChange(
                cancellationChangeKind,
                writeAdmission.ConnectionOwnership,
                writeAdmission.SessionId);
            await SendAsync(
                HttpMethod.Post,
                $"/session/{writeAdmission.SessionId}/abort",
                null,
                writeAdmission,
                _disposeCts.Token).ConfigureAwait(false);
            mutation.ThrowIfMutationOwnershipRetired();
            await RefreshAuthoritativeInteractionStateAsync(
                source: "cancel",
                writeAdmission: writeAdmission,
                plan: new RuntimeRefreshPlan(
                    RuntimeRefreshPlanKind.TargetedApprovalQuestion,
                    RuntimeRefreshRoute.Messages
                        | RuntimeRefreshRoute.Status
                        | RuntimeRefreshRoute.Approval
                        | RuntimeRefreshRoute.Question),
                reusePersistedAlwaysApprovals: false,
                cancellationToken: _disposeCts.Token).ConfigureAwait(false);
            mutation.ThrowIfMutationOwnershipRetired();
            _terminalPhase = RuntimeTerminalPhase.Closed;
            mutation.ThrowIfMutationOwnershipRetired();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            mutation.ThrowIfMutationOwnershipRetired();
            await RecoverFromCommandFailureAsync(ex, writeAdmission, cancellationToken).ConfigureAwait(false);
            mutation.ThrowIfMutationOwnershipRetired();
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
        var commit = await MutatePublicStateAsync(
            () =>
            {
                var variant = ResolveSelectedModelVariant(selection, _preferredModel?.Variant ?? Capabilities.CurrentModel?.Variant);
                _preferredModel = new OpenCodeModelSelection(selection.ProviderId, selection.ModelId, variant);
                _hasExplicitPreferredModel = true;
                UpdateCapabilitiesFromMessages(Messages);
                return true;
            },
            cancellationToken).ConfigureAwait(false);
        NotifyChanged(commit.ChangeKind);
    }

    public async Task SetVariantAsync(string? variant, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        using var mutation = await EnterSessionMutationAsync(cancellationToken).ConfigureAwait(false);
        var commit = await MutatePublicStateAsync(
            () =>
            {
                var model = _preferredModel ?? Capabilities.CurrentModel;
                _preferredModel = model is null
                    ? null
                    : new OpenCodeModelSelection(
                        model.ProviderId,
                        model.ModelId,
                        ResolveSelectedModelVariant(new OpenCodeModelSelection(model.ProviderId, model.ModelId, variant), null));
                _hasExplicitPreferredModel = _preferredModel is not null;
                UpdateCapabilitiesFromMessages(Messages);
                return true;
            },
            cancellationToken).ConfigureAwait(false);
        NotifyChanged(commit.ChangeKind);
    }

    public async Task SetAgentAsync(string agentName, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        using var mutation = await EnterSessionMutationAsync(cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(agentName))
        {
            throw new ArgumentException("Agent name is required.", nameof(agentName));
        }

        var commit = await MutatePublicStateAsync(
            () =>
            {
                _preferredAgent = agentName.Trim();
                _hasExplicitPreferredAgent = true;
                Capabilities = Capabilities with { CurrentAgent = _preferredAgent };
                return true;
            },
            cancellationToken).ConfigureAwait(false);
        NotifyChanged(commit.ChangeKind);
    }

    public async Task ExecuteCommandAsync(OpenCodeCommandInvocation invocation, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        using var mutation = await EnterEventWriteMutationAsync(cancellationToken).ConfigureAwait(false);
        ArgumentNullException.ThrowIfNull(invocation);

        if (string.IsNullOrWhiteSpace(invocation.Name))
        {
            throw new ArgumentException("Command name is required.", nameof(invocation));
        }

        var commandName = invocation.Name.Trim();
        var command = ResolveExecutableRuntimeCommand(commandName);
        await EnsureActiveSessionAsync(cancellationToken).ConfigureAwait(false);
        var writeAdmission = mutation.CaptureEventWriteAdmission();

        var runningCommit = await MutatePublicStateAsync(
            () =>
            {
                EnsureEventWriteResponseOwnership(writeAdmission);
                SetState(OpenCodeSessionState.Running, $"Running /{commandName}...");
                return true;
            },
            cancellationToken).ConfigureAwait(false);
        PublishCommittedProjectionChange(
            runningCommit.ChangeKind,
            writeAdmission.ConnectionOwnership,
            writeAdmission.SessionId);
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

        await SendRuntimeCommandAsync(
            $"/session/{writeAdmission.SessionId}/command",
            body,
            writeAdmission,
            cancellationToken).ConfigureAwait(false);
    }

    public async Task ExecuteShellCommandAsync(OpenCodeShellCommandInvocation invocation, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        using var mutation = await EnterEventWriteMutationAsync(cancellationToken).ConfigureAwait(false);
        ArgumentNullException.ThrowIfNull(invocation);
        await EnsureActiveSessionAsync(cancellationToken).ConfigureAwait(false);
        var writeAdmission = mutation.CaptureEventWriteAdmission();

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

        var runningCommit = await MutatePublicStateAsync(
            () =>
            {
                EnsureEventWriteResponseOwnership(writeAdmission);
                SetState(OpenCodeSessionState.Running, "Running shell command...");
                return true;
            },
            cancellationToken).ConfigureAwait(false);
        PublishCommittedProjectionChange(
            runningCommit.ChangeKind,
            writeAdmission.ConnectionOwnership,
            writeAdmission.SessionId);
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

        await SendRuntimeCommandAsync(
            $"/session/{writeAdmission.SessionId}/shell",
            body,
            writeAdmission,
            cancellationToken).ConfigureAwait(false);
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
        var writeAdmission = mutation.CaptureEventWriteAdmission();

        var model = GetRuntimeActionModel();
        var request = action switch
        {
            OpenCodeRuntimeActionKind.Compact when model is not null => (HttpMethod.Post, $"/session/{writeAdmission.SessionId}/summarize", (object?)new { providerID = model.ProviderId, modelID = model.ModelId }),
            OpenCodeRuntimeActionKind.Compact => throw new InvalidOperationException("A selected model is required to compact the active session."),
            OpenCodeRuntimeActionKind.Undo => (HttpMethod.Post, $"/session/{writeAdmission.SessionId}/revert", (object?)new { messageID = sourceMessageId }),
            OpenCodeRuntimeActionKind.Redo => (HttpMethod.Post, $"/session/{writeAdmission.SessionId}/unrevert", (object?)new { }),
            OpenCodeRuntimeActionKind.Fork => (HttpMethod.Post, $"/session/{writeAdmission.SessionId}/fork", forkRequestBody),
            OpenCodeRuntimeActionKind.Share => (HttpMethod.Post, $"/session/{writeAdmission.SessionId}/share", (object?)new { }),
            OpenCodeRuntimeActionKind.Unshare => (HttpMethod.Delete, $"/session/{writeAdmission.SessionId}/share", (object?)null),
            _ => throw new ArgumentOutOfRangeException(nameof(action), action, null),
        };
        try
        {
            if (action == OpenCodeRuntimeActionKind.Compact)
            {
                cancellationToken.ThrowIfCancellationRequested();
                StartCompactRequest(
                    request.Item1,
                    request.Item2,
                    request.Item3,
                    writeAdmission,
                    cancellationToken);
                return new OpenCodeRuntimeActionResult(action, "Compaction requested.");
            }

            var forkParentSessionId = action == OpenCodeRuntimeActionKind.Fork ? writeAdmission.SessionId : null;
            cancellationToken.ThrowIfCancellationRequested();
            using var document = await SendAndReadDocumentAsync(
                request.Item1,
                request.Item2,
                request.Item3,
                writeAdmission,
                _disposeCts.Token).ConfigureAwait(false);
            var result = ParseRuntimeActionResult(action, document.RootElement, forkParentSessionId, sourceMessageId);
            mutation.ThrowIfMutationOwnershipRetired();
            return result;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            mutation.ThrowIfMutationOwnershipRetired();
            await RecoverFromCommandFailureAsync(
                ex,
                writeAdmission,
                cancellationToken).ConfigureAwait(false);
            mutation.ThrowIfMutationOwnershipRetired();
            throw;
        }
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
            var unsupportedCommit = await MutatePublicStateAsync(
                () =>
                {
                    MarkSessionCatalogRouteUnsupported();
                    return true;
                },
                cancellationToken).ConfigureAwait(false);
            NotifyChanged(unsupportedCommit.ChangeKind);
            throw new NotSupportedException("The active OpenCode runtime does not expose session catalog listing.");
        }

        var supportedCommit = await MutatePublicStateAsync(
            () =>
            {
                MarkSessionCatalogRouteSupported();
                return true;
            },
            cancellationToken).ConfigureAwait(false);
        NotifyChanged(supportedCommit.ChangeKind);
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

        var supportedCommit = await MutatePublicStateAsync(
            () =>
            {
                MarkSessionCatalogRouteSupported();
                return true;
            },
            cancellationToken).ConfigureAwait(false);
        NotifyChanged(supportedCommit.ChangeKind);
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
            var visibleReferences = ExtractChildSessionReferences(GetVisibleLiveMessages(_liveMessages), normalizedSessionId);
            return MergeVisibleChildSessionReferences(routeChildren, visibleReferences);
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
            && string.Equals(_restoredPendingApproval.RequestId, decision.RequestId, StringComparison.Ordinal)
            && IsInteractionVisible(_restoredPendingApproval.MessageId, _restoredPendingApproval.ToolCallId)
            && !(_livePendingApproval is { } livePendingApproval
                && string.Equals(livePendingApproval.RequestId, decision.RequestId, StringComparison.Ordinal)
                && string.Equals(livePendingApproval.SessionId, SessionId, StringComparison.Ordinal)
                && IsInteractionVisible(livePendingApproval.MessageId, livePendingApproval.ToolCallId)))
        {
            var request = _restoredPendingApproval;
            var commit = await MutatePublicStateAsync(
                () =>
                {
                    _restoredPendingApproval = null;
                    RebuildCombinedState();
                    SetState(OpenCodeSessionState.Ready, "Ready");
                    return true;
                },
                cancellationToken).ConfigureAwait(false);
            if (request is not null)
            {
                await RecordApprovalDecisionAsync(request, decision, cancellationToken).ConfigureAwait(false);
            }

            await CaptureRecoverableBoundaryAsync(cancellationToken).ConfigureAwait(false);
            NotifyChanged(
                commit.ChangeKind);
            return;
        }

        EnsureCurrentPendingApprovalRequest(decision.RequestId);
        var pendingApproval = _livePendingApproval!;
        var writeAdmission = mutation.CaptureEventWriteAdmission();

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
            }, writeAdmission, _disposeCts.Token).ConfigureAwait(false);
            mutation.ThrowIfMutationOwnershipRetired();
            await RecordApprovalDecisionAsync(
                pendingApproval,
                decision,
                CancellationToken.None,
                writeAdmission).ConfigureAwait(false);
            await RefreshAuthoritativeInteractionStateAsync(
                source: "permission-response",
                writeAdmission: writeAdmission,
                plan: CreateInteractionResponseRefreshPlan(),
                reusePersistedAlwaysApprovals: true,
                cancellationToken: _disposeCts.Token).ConfigureAwait(false);
            mutation.ThrowIfMutationOwnershipRetired();

        }
        catch (OperationCanceledException)
        {
            if (responseClaim is { } claim)
            {
                if (await ReconcileCancelledInteractionResponseAsync(claim, writeAdmission).ConfigureAwait(false))
                {
                    mutation.ThrowIfMutationOwnershipRetired();
                    await RecordApprovalDecisionAsync(
                        pendingApproval,
                        decision,
                        CancellationToken.None,
                        writeAdmission).ConfigureAwait(false);
                }
            }

            throw;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (responseClaim is { } claim
                && await ReconcileCancelledInteractionResponseAsync(claim, writeAdmission).ConfigureAwait(false))
            {
                mutation.ThrowIfMutationOwnershipRetired();
                await RecordApprovalDecisionAsync(
                    pendingApproval,
                    decision,
                    CancellationToken.None,
                    writeAdmission).ConfigureAwait(false);
                mutation.ThrowIfMutationOwnershipRetired();
                return;
            }

            mutation.ThrowIfMutationOwnershipRetired();
            await RecoverFromCommandFailureAsync(
                ex,
                writeAdmission,
                cancellationToken).ConfigureAwait(false);
            mutation.ThrowIfMutationOwnershipRetired();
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
            && string.Equals(_restoredPendingQuestion.RequestId, response.RequestId, StringComparison.Ordinal)
            && IsInteractionVisible(_restoredPendingQuestion.MessageId, _restoredPendingQuestion.ToolCallId)
            && !(_livePendingQuestion is { } livePendingQuestion
                && string.Equals(livePendingQuestion.RequestId, response.RequestId, StringComparison.Ordinal)
                && string.Equals(livePendingQuestion.SessionId, SessionId, StringComparison.Ordinal)
                && IsInteractionVisible(livePendingQuestion.MessageId, livePendingQuestion.ToolCallId)))
        {
            var commit = await MutatePublicStateAsync(
                () =>
                {
                    _restoredPendingQuestion = null;
                    RebuildCombinedState();
                    SetState(OpenCodeSessionState.Ready, "Ready");
                    return true;
                },
                cancellationToken).ConfigureAwait(false);
            await CaptureRecoverableBoundaryAsync(cancellationToken).ConfigureAwait(false);
            NotifyChanged(
                commit.ChangeKind);
            return;
        }

        EnsureCurrentPendingQuestionRequest(response.RequestId);
        var writeAdmission = mutation.CaptureEventWriteAdmission();

        InteractionResponseKey? responseClaim = null;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            responseClaim = await ClaimInteractionResponseAsync("question", _livePendingQuestion!.SessionId, response.RequestId, cancellationToken).ConfigureAwait(false);
            await SendAsync(HttpMethod.Post, $"/question/{response.RequestId}/reply", new
            {
                answers = response.Answers,
            }, writeAdmission, _disposeCts.Token).ConfigureAwait(false);
            mutation.ThrowIfMutationOwnershipRetired();
            await RefreshAuthoritativeInteractionStateAsync(
                source: "question-response",
                writeAdmission: writeAdmission,
                plan: CreateInteractionResponseRefreshPlan(),
                reusePersistedAlwaysApprovals: true,
                cancellationToken: _disposeCts.Token).ConfigureAwait(false);
            mutation.ThrowIfMutationOwnershipRetired();

        }
        catch (OperationCanceledException)
        {
            if (responseClaim is { } claim)
            {
                _ = await ReconcileCancelledInteractionResponseAsync(claim, writeAdmission).ConfigureAwait(false);
            }

            throw;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (responseClaim is { } claim
                && await ReconcileCancelledInteractionResponseAsync(claim, writeAdmission).ConfigureAwait(false))
            {
                mutation.ThrowIfMutationOwnershipRetired();
                return;
            }

            mutation.ThrowIfMutationOwnershipRetired();
            await RecoverFromCommandFailureAsync(
                ex,
                writeAdmission,
                cancellationToken).ConfigureAwait(false);
            mutation.ThrowIfMutationOwnershipRetired();
            throw;
        }
    }

    public async Task RejectQuestionAsync(string requestId, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        using var mutation = await EnterSessionMutationAsync(cancellationToken).ConfigureAwait(false);
        EnsureActiveSession();

        if (_restoredPendingQuestion is not null
            && string.Equals(_restoredPendingQuestion.RequestId, requestId, StringComparison.Ordinal)
            && IsInteractionVisible(_restoredPendingQuestion.MessageId, _restoredPendingQuestion.ToolCallId)
            && !(_livePendingQuestion is { } livePendingQuestion
                && string.Equals(livePendingQuestion.RequestId, requestId, StringComparison.Ordinal)
                && string.Equals(livePendingQuestion.SessionId, SessionId, StringComparison.Ordinal)
                && IsInteractionVisible(livePendingQuestion.MessageId, livePendingQuestion.ToolCallId)))
        {
            var commit = await MutatePublicStateAsync(
                () =>
                {
                    _restoredPendingQuestion = null;
                    RebuildCombinedState();
                    SetState(OpenCodeSessionState.Ready, "Ready");
                    return true;
                },
                cancellationToken).ConfigureAwait(false);
            await CaptureRecoverableBoundaryAsync(cancellationToken).ConfigureAwait(false);
            NotifyChanged(
                commit.ChangeKind);
            return;
        }

        EnsureCurrentPendingQuestionRequest(requestId);
        var writeAdmission = mutation.CaptureEventWriteAdmission();

        InteractionResponseKey? responseClaim = null;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            responseClaim = await ClaimInteractionResponseAsync("question", _livePendingQuestion!.SessionId, requestId, cancellationToken).ConfigureAwait(false);
            await SendAsync(
                HttpMethod.Post,
                $"/question/{requestId}/reject",
                null,
                writeAdmission,
                _disposeCts.Token).ConfigureAwait(false);
            mutation.ThrowIfMutationOwnershipRetired();
            await RefreshAuthoritativeInteractionStateAsync(
                source: "question-reject",
                writeAdmission: writeAdmission,
                plan: CreateInteractionResponseRefreshPlan(),
                reusePersistedAlwaysApprovals: true,
                cancellationToken: _disposeCts.Token).ConfigureAwait(false);
            mutation.ThrowIfMutationOwnershipRetired();

        }
        catch (OperationCanceledException)
        {
            if (responseClaim is { } claim)
            {
                _ = await ReconcileCancelledInteractionResponseAsync(claim, writeAdmission).ConfigureAwait(false);
            }

            throw;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (responseClaim is { } claim
                && await ReconcileCancelledInteractionResponseAsync(claim, writeAdmission).ConfigureAwait(false))
            {
                mutation.ThrowIfMutationOwnershipRetired();
                return;
            }

            mutation.ThrowIfMutationOwnershipRetired();
            await RecoverFromCommandFailureAsync(
                ex,
                writeAdmission,
                cancellationToken).ConfigureAwait(false);
            mutation.ThrowIfMutationOwnershipRetired();
            throw;
        }
    }

    private async Task RefreshAuthoritativeInteractionStateAsync(
        string source,
        RuntimeEventWriteAdmission writeAdmission,
        RuntimeRefreshPlan plan,
        bool reusePersistedAlwaysApprovals,
        CancellationToken cancellationToken)
    {
        EnsureEventWriteResponseOwnership(writeAdmission);
        var kind = OpenCodeSessionChangeKind.State
            | OpenCodeSessionChangeKind.Approval
            | OpenCodeSessionChangeKind.Question;
        if (HasRefreshRoute(plan, RuntimeRefreshRoute.Messages))
        {
            kind |= OpenCodeSessionChangeKind.Transcript;
        }

        var result = await RefreshAllCoreAsync(
            kind,
            cancellationToken,
            source,
            direct: true,
            routePlan: plan,
            mutationLockAlreadyHeld: true,
            refreshConnectionOwnership: writeAdmission.ConnectionOwnership,
            reusePersistedAlwaysApprovals: reusePersistedAlwaysApprovals).ConfigureAwait(false);
        EnsureEventWriteResponseOwnership(writeAdmission);
        await PublishRefreshResultAsync(result, cancellationToken).ConfigureAwait(false);
        EnsureEventWriteResponseOwnership(writeAdmission);
    }

    private void EnsureCurrentPendingApprovalRequest(string requestId)
    {
        if (string.IsNullOrWhiteSpace(requestId)
            || _livePendingApproval is null
            || !string.Equals(_livePendingApproval.RequestId, requestId, StringComparison.Ordinal)
            || !string.Equals(_livePendingApproval.SessionId, SessionId, StringComparison.Ordinal)
            || !IsInteractionVisible(_livePendingApproval.MessageId, _livePendingApproval.ToolCallId))
        {
            throw new InvalidOperationException("The approval request is not pending for the active OpenCode session.");
        }
    }

    private void EnsureCurrentPendingQuestionRequest(string requestId)
    {
        if (string.IsNullOrWhiteSpace(requestId)
            || _livePendingQuestion is null
            || !string.Equals(_livePendingQuestion.RequestId, requestId, StringComparison.Ordinal)
            || !string.Equals(_livePendingQuestion.SessionId, SessionId, StringComparison.Ordinal)
            || !IsInteractionVisible(_livePendingQuestion.MessageId, _livePendingQuestion.ToolCallId))
        {
            throw new InvalidOperationException("The question request is not pending for the active OpenCode session.");
        }
    }

    private async Task<InteractionResponseKey> ClaimInteractionResponseAsync(
        string kind,
        string sessionId,
        string requestId,
        CancellationToken cancellationToken,
        bool requirePending = true,
        string? expectedEventSessionId = null,
        RuntimeEventConnectionOwnership? connectionOwnership = null,
        long? expectedOperatorStateRevision = null)
    {
        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (expectedEventSessionId is not null && connectionOwnership is { } ownership)
            {
                EnsureCurrentEventConnectionOwnership(expectedEventSessionId, ownership);
            }
            if (expectedOperatorStateRevision is { } operatorRevision
                && _operatorStateRevision != operatorRevision)
            {
                throw new InvalidOperationException("The exact interaction request revision is no longer current.");
            }

            if (requirePending)
            {
                var pending = kind == "permission"
                    ? _livePendingApproval is { } approval
                      && string.Equals(approval.SessionId, sessionId, StringComparison.Ordinal)
                      && string.Equals(approval.RequestId, requestId, StringComparison.Ordinal)
                      && IsInteractionVisible(approval.MessageId, approval.ToolCallId)
                      || _liveRoutedChildPendingApprovals.Any(approval =>
                          string.Equals(approval.SessionId, sessionId, StringComparison.Ordinal)
                          && string.Equals(approval.RequestId, requestId, StringComparison.Ordinal))
                    : _livePendingQuestion is { } question
                      && string.Equals(question.SessionId, sessionId, StringComparison.Ordinal)
                      && string.Equals(question.RequestId, requestId, StringComparison.Ordinal)
                      && IsInteractionVisible(question.MessageId, question.ToolCallId)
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

    private async Task<bool> ReconcileCancelledInteractionResponseAsync(
        InteractionResponseKey claim,
        RuntimeEventWriteAdmission writeAdmission)
    {
        try
        {
            await RefreshAuthoritativeInteractionStateAsync(
                source: "interaction-response-outcome",
                writeAdmission: writeAdmission,
                plan: CreateInteractionResponseRefreshPlan(),
                reusePersistedAlwaysApprovals: false,
                cancellationToken: _disposeCts.Token).ConfigureAwait(false);
            lock (_interactionResponseSync)
            {
                return !_attemptedInteractionResponses.Contains(claim);
            }
        }
        catch
        {
            return false;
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
        var writeAdmission = mutation.CaptureEventWriteAdmission();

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
            }, writeAdmission, _disposeCts.Token).ConfigureAwait(false);
            mutation.ThrowIfMutationOwnershipRetired();
            await RecordApprovalDecisionAsync(
                request,
                decision,
                CancellationToken.None,
                writeAdmission).ConfigureAwait(false);
            await RefreshAuthoritativeInteractionStateAsync(
                source: "routed-permission-response",
                writeAdmission: writeAdmission,
                plan: CreateInteractionResponseRefreshPlan(),
                reusePersistedAlwaysApprovals: true,
                cancellationToken: _disposeCts.Token).ConfigureAwait(false);
            mutation.ThrowIfMutationOwnershipRetired();

        }
        catch (OperationCanceledException)
        {
            if (responseClaim is { } claim)
            {
                if (await ReconcileCancelledInteractionResponseAsync(claim, writeAdmission).ConfigureAwait(false))
                {
                    mutation.ThrowIfMutationOwnershipRetired();
                    await RecordApprovalDecisionAsync(
                        request,
                        decision,
                        CancellationToken.None,
                        writeAdmission).ConfigureAwait(false);
                }
            }

            throw;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (responseClaim is { } claim
                && await ReconcileCancelledInteractionResponseAsync(claim, writeAdmission).ConfigureAwait(false))
            {
                mutation.ThrowIfMutationOwnershipRetired();
                await RecordApprovalDecisionAsync(
                    request,
                    decision,
                    CancellationToken.None,
                    writeAdmission).ConfigureAwait(false);
                mutation.ThrowIfMutationOwnershipRetired();
                return;
            }

            mutation.ThrowIfMutationOwnershipRetired();
            await RecoverFromCommandFailureAsync(
                ex,
                writeAdmission,
                cancellationToken).ConfigureAwait(false);
            mutation.ThrowIfMutationOwnershipRetired();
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
        var writeAdmission = mutation.CaptureEventWriteAdmission();

        InteractionResponseKey? responseClaim = null;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            responseClaim = await ClaimInteractionResponseAsync("question", request.SessionId, response.RequestId, cancellationToken).ConfigureAwait(false);
            await SendAsync(HttpMethod.Post, $"/question/{response.RequestId}/reply", new
            {
                answers = response.Answers,
            }, writeAdmission, _disposeCts.Token).ConfigureAwait(false);
            mutation.ThrowIfMutationOwnershipRetired();
            await RefreshAuthoritativeInteractionStateAsync(
                source: "routed-question-response",
                writeAdmission: writeAdmission,
                plan: CreateInteractionResponseRefreshPlan(),
                reusePersistedAlwaysApprovals: true,
                cancellationToken: _disposeCts.Token).ConfigureAwait(false);
            mutation.ThrowIfMutationOwnershipRetired();

        }
        catch (OperationCanceledException)
        {
            if (responseClaim is { } claim)
            {
                _ = await ReconcileCancelledInteractionResponseAsync(claim, writeAdmission).ConfigureAwait(false);
            }

            throw;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (responseClaim is { } claim
                && await ReconcileCancelledInteractionResponseAsync(claim, writeAdmission).ConfigureAwait(false))
            {
                mutation.ThrowIfMutationOwnershipRetired();
                return;
            }

            mutation.ThrowIfMutationOwnershipRetired();
            await RecoverFromCommandFailureAsync(
                ex,
                writeAdmission,
                cancellationToken).ConfigureAwait(false);
            mutation.ThrowIfMutationOwnershipRetired();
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
        var writeAdmission = mutation.CaptureEventWriteAdmission();

        InteractionResponseKey? responseClaim = null;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            responseClaim = await ClaimInteractionResponseAsync("question", request.SessionId, request.RequestId, cancellationToken).ConfigureAwait(false);
            await SendAsync(
                HttpMethod.Post,
                $"/question/{request.RequestId}/reject",
                null,
                writeAdmission,
                _disposeCts.Token).ConfigureAwait(false);
            mutation.ThrowIfMutationOwnershipRetired();
            await RefreshAuthoritativeInteractionStateAsync(
                source: "routed-question-reject",
                writeAdmission: writeAdmission,
                plan: CreateInteractionResponseRefreshPlan(),
                reusePersistedAlwaysApprovals: true,
                cancellationToken: _disposeCts.Token).ConfigureAwait(false);
            mutation.ThrowIfMutationOwnershipRetired();

        }
        catch (OperationCanceledException)
        {
            if (responseClaim is { } claim)
            {
                _ = await ReconcileCancelledInteractionResponseAsync(claim, writeAdmission).ConfigureAwait(false);
            }

            throw;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (responseClaim is { } claim
                && await ReconcileCancelledInteractionResponseAsync(claim, writeAdmission).ConfigureAwait(false))
            {
                mutation.ThrowIfMutationOwnershipRetired();
                return;
            }

            mutation.ThrowIfMutationOwnershipRetired();
            await RecoverFromCommandFailureAsync(
                ex,
                writeAdmission,
                cancellationToken).ConfigureAwait(false);
            mutation.ThrowIfMutationOwnershipRetired();
            throw;
        }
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
        return SelectSafeRoutedChildRequests(requests, IsSafeRoutedChildApprovalRequest, SameRoutedApprovalRequest, applyVisibility: true);
    }

    private IReadOnlyList<OpenCodeQuestionRequest> SelectSafeRoutedChildQuestions(IReadOnlyList<OpenCodeQuestionRequest> requests)
    {
        return SelectSafeRoutedChildRequests(requests, IsSafeRoutedChildQuestionRequest, SameRoutedQuestionRequest, applyVisibility: true);
    }

    private IReadOnlyList<OpenCodeApprovalRequest> SelectRoutableChildApprovals(IReadOnlyList<OpenCodeApprovalRequest> requests)
    {
        return SelectSafeRoutedChildRequests(requests, IsSafeRoutedChildApprovalRequest, SameRoutedApprovalRequest, applyVisibility: false);
    }

    private IReadOnlyList<OpenCodeQuestionRequest> SelectRoutableChildQuestions(IReadOnlyList<OpenCodeQuestionRequest> requests)
    {
        return SelectSafeRoutedChildRequests(requests, IsSafeRoutedChildQuestionRequest, SameRoutedQuestionRequest, applyVisibility: false);
    }

    private IReadOnlyList<TRequest> SelectSafeRoutedChildRequests<TRequest>(
        IReadOnlyList<TRequest> requests,
        Func<TRequest, OpenCodeSessionBoundTask, bool> isSafeMatch,
        Func<TRequest, TRequest, bool> sameRequest,
        bool applyVisibility)
    {
        var safeTasks = GetSafeActiveChildTasksInOrder(applyVisibility: applyVisibility);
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

    private IReadOnlyList<OpenCodeSessionBoundTask> GetSafeActiveChildTasksInOrder(
        bool includeResumedActivity = false,
        bool applyVisibility = true)
    {
        var sourceMessages = applyVisibility ? GetVisibleLiveMessages(_liveMessages) : _liveMessages;
        var childSessionReferences = applyVisibility ? Capabilities.ChildSessions : _routeChildSessionReferences;
        var tasks = ExtractChildTaskLifecycles(sourceMessages, SessionId, childSessionReferences)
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
            var transcriptAcquisitionDrain = CaptureTranscriptAcquisitionDrain();
            _disposeCts.Cancel();
            await _sessionMutationLock.WaitAsync().ConfigureAwait(false);
            CompactRequestObserverRetirement compactRequestObserverRetirement;
            try
            {
                await _eventApplicationLock.WaitAsync().ConfigureAwait(false);
                try
                {
                    compactRequestObserverRetirement = RetireCompactRequestObservers();
                    await _stateLock.WaitAsync().ConfigureAwait(false);
                    try
                    {
                        RetireTranscriptPresentationForDisposal();
                        SetState(OpenCodeSessionState.Disposed, "Disposed");
                        _frozenNotificationSessionId = HasActiveSession ? SessionId : null;
                        _frozenNotificationEventLoopGeneration = _eventLoopGeneration;
                        _disposed = true;
                        CompleteObservers();
                    }
                    finally
                    {
                        _stateLock.Release();
                    }
                }
                finally
                {
                    _eventApplicationLock.Release();
                }
            }
            finally
            {
                _sessionMutationLock.Release();
            }
            await DrainCompactRequestObserversAsync(compactRequestObserverRetirement).ConfigureAwait(false);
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

            await RetireGlobalConnectionBaselineAsync().ConfigureAwait(false);
            try
            {
                await transcriptAcquisitionDrain.ConfigureAwait(false);
            }
            catch
            {
            }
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

            var pendingChildTaskActivityTimer = InvalidatePendingChildTaskActivity();

            await DrainPendingChildTaskActivityTimerAsync(pendingChildTaskActivityTimer).ConfigureAwait(false);
            await DrainChildTaskActivityInitializationsAsync().ConfigureAwait(false);
            await DisposeChildTaskAcquisitionAsync().ConfigureAwait(false);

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

            _httpClient?.Dispose();
            if (_serverLease is not null)
            {
                await _serverLease.DisposeAsync().ConfigureAwait(false);
            }

            _liveMessageUpdateRevisions.Clear();
            _livePartUpdateRevisionsByMessageId.Clear();
            _liveTextDeltaAccumulators.Clear();
            _optimisticRollbackMessageIds.Clear();
            _activePendingSubmittedPromptPreexistingMessageIds.Clear();
            _retiredSubmittedPromptSourceMessageIds.Clear();
            _activeSubmittedPromptTurn = null;
            ClearActivePendingSubmittedPromptProvisionalAlias();
            _removedLiveMessageRevisions.Clear();
            _removedLivePartRevisionsByMessageId.Clear();
            _sessionLifecycleLock.Dispose();
            _refreshLock.Dispose();
            _eventApplicationLock.Dispose();
            _approvalHistoryOperationLock.Dispose();
            _sessionMutationLock.Dispose();
            _stateLock.Dispose();
            _mutationAdmissionCts.Dispose();
            _disposeCts.Dispose();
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

            var initializingCommit = await MutatePublicStateAsync(
                () =>
                {
                    SetState(OpenCodeSessionState.Initializing, "Creating OpenCode session...");
                    return true;
                },
                cancellationToken).ConfigureAwait(false);
            NotifyChanged(initializingCommit.ChangeKind);
            var sessionInfo = await CreateSessionAsync(cancellationToken).ConfigureAwait(false);
            var sessionInfoChangeKind = await ApplySessionInfoAsync(sessionInfo, cancellationToken).ConfigureAwait(false);
            var capabilitiesCommit = await MutatePublicStateAsync(
                () =>
                {
                    Capabilities = ApplySessionScopedCapabilities(Capabilities);
                    return true;
                },
                cancellationToken).ConfigureAwait(false);
            var initialBaselineContribution = sessionInfoChangeKind | capabilitiesCommit.ChangeKind;
            await StartEventLoopIfNeededAsync(
                initialBaselineContribution,
                cancellationToken).ConfigureAwait(false);
            _ = await RefreshInitialSessionBaselineAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            var faultCommit = await MutatePublicStateAsync(
                () =>
                {
                    LastError = ex.Message;
                    SetState(OpenCodeSessionState.Faulted, ex.Message);
                    return true;
                },
                CancellationToken.None).ConfigureAwait(false);
            NotifyChanged(faultCommit.ChangeKind);
            throw;
        }
        finally
        {
            _sessionLifecycleLock.Release();
        }
    }

    private async Task StartEventLoopIfNeededAsync(
        OpenCodeSessionChangeKind initialBaselineContribution,
        CancellationToken cancellationToken)
    {
        _ = cancellationToken;
        var generationToken = _disposeCts.Token;
        if (_serverLease?.GlobalEventHub is { } globalEventHub)
        {
            await StartGlobalEventSubscriptionIfNeededAsync(
                globalEventHub,
                initialBaselineContribution,
                generationToken).ConfigureAwait(false);
            await StartCatalogGlobalEventSubscriptionIfNeededAsync(generationToken).ConfigureAwait(false);
            return;
        }

        await _eventApplicationLock.WaitAsync(generationToken).ConfigureAwait(false);
        try
        {
            StartPerSessionEventLoopIfNeeded(initialBaselineContribution);
        }
        finally
        {
            _eventApplicationLock.Release();
        }
    }

    private async Task<RuntimeEventConnectionOwnership> RefreshInitialSessionBaselineAsync(CancellationToken cancellationToken)
    {
        if (_serverLease?.GlobalEventHub is not { } globalEventHub)
        {
            string perSessionId;
            long perSessionEventLoopGeneration;
            Task<long> connectionReady;
            lock (_eventLoopSync)
            {
                perSessionId = _eventLoopSessionId ?? SessionId;
                perSessionEventLoopGeneration = _eventLoopGeneration;
                connectionReady = _perSessionConnectionReady.Task;
            }

            var perSessionConnectionEpoch = await connectionReady.WaitAsync(cancellationToken).ConfigureAwait(false);
            var ownership = new RuntimeEventConnectionOwnership(
                perSessionEventLoopGeneration,
                perSessionConnectionEpoch);
            await EnsureGlobalConnectionBaselineAsync(
                perSessionId,
                ownership.EventLoopGeneration,
                ownership.ConnectionEpoch,
                cancellationToken).ConfigureAwait(false);
            EnsureCurrentEventConnectionOwnership(perSessionId, ownership);
            return ownership;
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

        var connectionOwnership = new RuntimeEventConnectionOwnership(eventLoopGeneration, connectionEpoch);
        await EnsureGlobalConnectionBaselineAsync(
            sessionId,
            connectionOwnership.EventLoopGeneration,
            connectionOwnership.ConnectionEpoch,
            cancellationToken).ConfigureAwait(false);
        EnsureCurrentEventConnectionOwnership(sessionId, connectionOwnership);
        return connectionOwnership;
    }

    private void InstallGlobalConnectionBaselineOwnerLocked(
        string sessionId,
        long eventLoopGeneration,
        OpenCodeSessionChangeKind contribution)
    {
        lock (_globalConnectionBaselineSync)
        {
            if (_globalConnectionBaselineOwner is { } existing
                && existing.Matches(sessionId, eventLoopGeneration)
                && !existing.Cancellation.IsCancellationRequested)
            {
                existing.InitialContribution |= contribution;
                return;
            }

            _globalConnectionBaselineAcquisition?.Cancellation.Cancel();
            _globalConnectionBaselineOwner?.Cancellation.Cancel();
            _globalConnectionBaselineOwner = new GlobalConnectionBaselineOwner(
                sessionId,
                eventLoopGeneration,
                CancellationTokenSource.CreateLinkedTokenSource(_disposeCts.Token))
            {
                InitialContribution = contribution,
            };
        }
    }

    private void PublishCommittedProjectionChange(
        OpenCodeSessionChangeKind contribution,
        RuntimeEventConnectionOwnership? ownership = null,
        string? expectedSessionId = null,
        bool completesInitialBaseline = false,
        bool marksInitialBaselineCommitted = false)
    {
        if (contribution == OpenCodeSessionChangeKind.None && !completesInitialBaseline)
        {
            return;
        }

        if (!HasActiveSession)
        {
            NotifyChanged(contribution);
            return;
        }

        var sessionId = expectedSessionId ?? SessionId;
        lock (_eventLoopSync)
        {
            var publicationOwnership = ownership
                ?? new RuntimeEventConnectionOwnership(
                    _eventLoopGeneration,
                    Math.Max(1, _eventConnectionEpoch));
            if (!IsCurrentEventLoopSessionLocked(sessionId, publicationOwnership.EventLoopGeneration))
            {
                throw new OperationCanceledException("The committed projection belongs to a retired Runtime session generation.");
            }

            lock (_globalConnectionBaselineSync)
            {
                if (_globalConnectionBaselineOwner is not { } owner
                    || !owner.Matches(sessionId, publicationOwnership.EventLoopGeneration)
                    || owner.Cancellation.IsCancellationRequested)
                {
                    throw new OperationCanceledException("The committed projection publication owner retired before observer enqueue.");
                }

                if (owner.InitialPublicationPending)
                {
                    owner.InitialBaselineCommitted |= marksInitialBaselineCommitted;
                    owner.InitialContribution |= contribution;
                    if (!completesInitialBaseline)
                    {
                        return;
                    }

                    NotifyChanged(
                        owner.InitialContribution,
                        sessionId,
                        publicationOwnership);
                    owner.InitialContribution = OpenCodeSessionChangeKind.None;
                    owner.InitialPublicationPending = false;
                    return;
                }

                NotifyChanged(contribution, sessionId, publicationOwnership);
            }
        }
    }

    private async Task EnsureGlobalConnectionBaselineAsync(
        string sessionId,
        long eventLoopGeneration,
        long connectionEpoch,
        CancellationToken cancellationToken)
    {
        while (true)
        {
            GlobalConnectionBaselineAcquisition? admittedAcquisition = null;
            GlobalConnectionBaselineAcquisition? retiringAcquisition = null;
            lock (_globalConnectionBaselineSync)
            {
                if (_globalConnectionBaselineOwner is not { } owner
                    || !owner.Matches(sessionId, eventLoopGeneration)
                    || owner.Cancellation.IsCancellationRequested)
                {
                    throw new OperationCanceledException("The managed global event baseline belongs to a retired Runtime session generation.");
                }
                if (_globalConnectionBaselineAcquisition is { } existing)
                {
                    if (ReferenceEquals(existing.Owner, owner)
                        && existing.ConnectionEpoch == connectionEpoch)
                    {
                        admittedAcquisition = existing;
                    }
                    else
                    {
                        existing.Cancellation.Cancel();
                        retiringAcquisition = existing;
                    }
                }
                else
                {
                    var acquisitionCancellation = CancellationTokenSource.CreateLinkedTokenSource(owner.Cancellation.Token);
                    var acquisition = new GlobalConnectionBaselineAcquisition(
                        owner,
                        connectionEpoch,
                        acquisitionCancellation);
                    admittedAcquisition = acquisition;
                    _globalConnectionBaselineAcquisition = acquisition;
                    acquisition.Task = Task.Run(
                        () => RunGlobalConnectionBaselineOwnerAsync(acquisition),
                        CancellationToken.None);
                }
            }

            if (retiringAcquisition is not null)
            {
                try
                {
                    await retiringAcquisition.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
                }
                catch when (!cancellationToken.IsCancellationRequested)
                {
                }
                cancellationToken.ThrowIfCancellationRequested();
                lock (_globalConnectionBaselineSync)
                {
                    if (ReferenceEquals(_globalConnectionBaselineAcquisition, retiringAcquisition)
                        && retiringAcquisition.Task.IsCompleted)
                    {
                        _globalConnectionBaselineAcquisition = null;
                        retiringAcquisition.Cancellation.Dispose();
                    }
                }
                continue;
            }

            await admittedAcquisition!.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            OpenEventWritePermit(sessionId, eventLoopGeneration, connectionEpoch);
            return;
        }
    }

    private async Task RunGlobalConnectionBaselineOwnerAsync(GlobalConnectionBaselineAcquisition acquisition)
    {
        var owner = acquisition.Owner;
        var cancellationToken = acquisition.Cancellation.Token;
        if (!IsCurrentEventLoopSession(owner.SessionId, owner.EventLoopGeneration))
        {
            throw new OperationCanceledException("The managed global event baseline belongs to a retired Runtime session generation.");
        }

        var initialBaseline = !owner.InitialBaselineApplied;
        var connectionOwnership = new RuntimeEventConnectionOwnership(
            owner.EventLoopGeneration,
            acquisition.ConnectionEpoch);
        EnsureCurrentEventConnectionOwnership(owner.SessionId, connectionOwnership);
        try
        {
            await ApplyGlobalConnectionBaselineAsync(
                initialBaseline,
                owner.SessionId,
                connectionOwnership,
                cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            if (exception is not OperationCanceledException || owner.InitialBaselineCommitted)
            {
                PublishCommittedProjectionChange(
                    OpenCodeSessionChangeKind.None,
                    connectionOwnership,
                    owner.SessionId,
                    completesInitialBaseline: true);
            }
            throw;
        }
        lock (_eventLoopSync)
        {
            if (!IsCurrentEventLoopSessionLocked(owner.SessionId, owner.EventLoopGeneration)
                || owner.EventLoopGeneration != _eventConnectionGeneration
                || acquisition.ConnectionEpoch != _eventConnectionEpoch
                || _eventConnectionRetired)
            {
                throw new OperationCanceledException("The completed transcript baseline belongs to a retired connection epoch.");
            }
        }
        lock (_globalConnectionBaselineSync)
        {
            if (!ReferenceEquals(_globalConnectionBaselineOwner, owner)
                || !ReferenceEquals(_globalConnectionBaselineAcquisition, acquisition))
            {
                throw new OperationCanceledException("The completed transcript baseline owner was replaced before settlement.");
            }
            owner.InitialBaselineApplied = true;
        }
    }

    private void CancelGlobalConnectionBaselineOwner()
    {
        lock (_globalConnectionBaselineSync)
        {
            _globalConnectionBaselineAcquisition?.Cancellation.Cancel();
            _globalConnectionBaselineOwner?.Cancellation.Cancel();
        }
    }

    private void CancelGlobalConnectionBaselineOwner(RuntimeEventConnectionOwnership ownership)
    {
        lock (_globalConnectionBaselineSync)
        {
            if (_globalConnectionBaselineAcquisition is { } acquisition
                && acquisition.Owner.EventLoopGeneration == ownership.EventLoopGeneration
                && acquisition.ConnectionEpoch == ownership.ConnectionEpoch)
            {
                acquisition.Cancellation.Cancel();
            }
        }
    }

    private void CancelGlobalConnectionBaselineOwner(string sessionId, long eventLoopGeneration)
    {
        lock (_globalConnectionBaselineSync)
        {
            if (_globalConnectionBaselineOwner is not { } owner
                || !owner.Matches(sessionId, eventLoopGeneration))
            {
                return;
            }
            _globalConnectionBaselineAcquisition?.Cancellation.Cancel();
            owner.Cancellation.Cancel();
        }
    }

    private async Task RetireGlobalConnectionBaselineAsync()
    {
        GlobalConnectionBaselineOwner? owner;
        GlobalConnectionBaselineAcquisition? acquisition;
        lock (_globalConnectionBaselineSync)
        {
            owner = _globalConnectionBaselineOwner;
            acquisition = _globalConnectionBaselineAcquisition;
            acquisition?.Cancellation.Cancel();
            owner?.Cancellation.Cancel();
        }
        if (owner is null && acquisition is null)
        {
            return;
        }

        try
        {
            if (acquisition is not null)
            {
                await acquisition.Task.ConfigureAwait(false);
            }
        }
        catch
        {
        }
        lock (_globalConnectionBaselineSync)
        {
            if (ReferenceEquals(_globalConnectionBaselineAcquisition, acquisition))
            {
                _globalConnectionBaselineAcquisition = null;
                acquisition?.Cancellation.Dispose();
            }
            if (ReferenceEquals(_globalConnectionBaselineOwner, owner))
            {
                _globalConnectionBaselineOwner = null;
                owner?.Cancellation.Dispose();
            }
        }
    }

    private async Task EnsureEventConnectionBaselineOrThrowAsync(
        string sessionId,
        long eventLoopGeneration,
        long connectionEpoch,
        CancellationToken cancellationToken)
    {
        try
        {
            await EnsureGlobalConnectionBaselineAsync(
                sessionId,
                eventLoopGeneration,
                connectionEpoch,
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            throw new RuntimeTerminalEventException(
                NormalizeRuntimeOwnedErrorText(exception.Message),
                activeSessionDeleted: false);
        }
    }

    private void StartEventConnectionBaseline(
        string sessionId,
        long eventLoopGeneration,
        long connectionEpoch,
        CancellationToken cancellationToken)
    {
        _ = ObserveEventConnectionBaselineAsync(
            sessionId,
            eventLoopGeneration,
            connectionEpoch,
            cancellationToken);
    }

    private async Task ObserveEventConnectionBaselineAsync(
        string sessionId,
        long eventLoopGeneration,
        long connectionEpoch,
        CancellationToken cancellationToken)
    {
        try
        {
            await EnsureEventConnectionBaselineOrThrowAsync(
                sessionId,
                eventLoopGeneration,
                connectionEpoch,
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (
            cancellationToken.IsCancellationRequested
            || !IsCurrentEventConnectionOwnership(
                sessionId,
                new RuntimeEventConnectionOwnership(eventLoopGeneration, connectionEpoch)))
        {
        }
        catch (RuntimeTerminalEventException exception)
        {
            await LatchAndNotifyTerminalEventAsync(sessionId, eventLoopGeneration, exception, connectionEpoch).ConfigureAwait(false);
            lock (_eventLoopSync)
            {
                if (IsCurrentEventLoopSessionLocked(sessionId, eventLoopGeneration))
                {
                    _eventLoopCts?.Cancel();
                }
            }
        }
    }

    private async Task ApplyGlobalConnectionBaselineAsync(
        bool initialBaseline,
        string sessionId,
        RuntimeEventConnectionOwnership connectionOwnership,
        CancellationToken cancellationToken)
    {
        EnsureCurrentEventConnectionOwnership(sessionId, connectionOwnership);
        if (HasActiveSession)
        {
            var refreshResult = await RefreshAllCoreAsync(
                OpenCodeSessionChangeKind.None,
                cancellationToken,
                "event-baseline",
                direct: false,
                routePlan: CreateRefreshPlan(RuntimeRefreshPlanKind.FullReconcile),
                deferTerminalLatch: true,
                terminalEventLoopGeneration: connectionOwnership.EventLoopGeneration,
                refreshConnectionOwnership: connectionOwnership).ConfigureAwait(false);
            if (_upstreamBusy)
            {
                var stagedCommit = await MutatePublicStateAsync(
                    () => TryConfirmStagedContextConsumedOnProcessorBusy(connectionOwnership),
                    cancellationToken).ConfigureAwait(false);
                PublishCommittedProjectionChange(stagedCommit.ChangeKind, connectionOwnership, sessionId);
            }
            if (HasStagedReceipts())
            {
                await _stagedContextOperationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
                try
                {
                    await ReconcileStagedContextsAsync(
                        cancellationToken,
                        evidenceOwnership: connectionOwnership).ConfigureAwait(false);
                }
                finally
                {
                    _stagedContextOperationLock.Release();
                }
            }
            EnsureCurrentEventConnectionOwnership(sessionId, connectionOwnership);
            if (!initialBaseline)
            {
                var childActivityChanged = await RestartChildTaskActivitySubscriptionsAsync(
                    sessionId,
                    connectionOwnership,
                    cancellationToken).ConfigureAwait(false);
                EnsureCurrentEventConnectionOwnership(sessionId, connectionOwnership);
                PublishCommittedProjectionChange(childActivityChanged, connectionOwnership, sessionId);
            }

            await PublishRefreshResultAsync(refreshResult, cancellationToken).ConfigureAwait(false);
            PublishCommittedProjectionChange(
                OpenCodeSessionChangeKind.None,
                connectionOwnership,
                sessionId,
                completesInitialBaseline: true);
        }
    }

    private void StartPerSessionEventLoopIfNeeded(OpenCodeSessionChangeKind initialBaselineContribution)
    {
        if (_disposed || !HasActiveSession)
        {
            return;
        }

        var sessionId = SessionId;
        RuntimeEventConnectionOwnership retiredConnection = default;
        var receiptChangeKind = OpenCodeSessionChangeKind.None;
        ITimer? retiredPendingActivityTimer = null;
        _stateLock.Wait();
        try
        {
            lock (_eventLoopSync)
            {
                if (_disposed || string.IsNullOrWhiteSpace(sessionId) || !string.Equals(SessionId, sessionId, StringComparison.Ordinal))
                {
                    return;
                }

                if (_eventLoopTask is { IsCompleted: false }
                    && string.Equals(_eventLoopSessionId, sessionId, StringComparison.Ordinal))
                {
                    InstallGlobalConnectionBaselineOwnerLocked(
                        sessionId,
                        _eventLoopGeneration,
                        initialBaselineContribution);
                    return;
                }

                if (_eventConnectionEpoch > 0 && !_eventConnectionRetired)
                {
                    retiredConnection = new RuntimeEventConnectionOwnership(_eventLoopGeneration, _eventConnectionEpoch);
                    var retirement = MutatePublicStateUnderLock(
                        () => RetireConnectionOwnedWorkUnderStateLock(retiredConnection));
                    retiredPendingActivityTimer = retirement.Result;
                    receiptChangeKind = retirement.ChangeKind;
                }
            }
        }
        finally
        {
            _stateLock.Release();
        }

        // A replacement owner is about to be installed. Its mandatory baseline is the
        // coherent publication boundary for any receipt projection retired above.
        _ = receiptChangeKind;

        _stateLock.Wait();
        try
        {
            lock (_eventLoopSync)
            {
                if (retiredConnection.ConnectionEpoch > 0
                    && retiredConnection.EventLoopGeneration == _eventLoopGeneration
                    && retiredConnection.ConnectionEpoch == _eventConnectionEpoch)
                {
                    _eventConnectionRetired = true;
                }
                _eventLoopCts?.Cancel();
                CloseEventWritePermitLocked();
                _perSessionConnectionReady.TrySetCanceled();
                _perSessionConnectionReady = new TaskCompletionSource<long>(TaskCreationOptions.RunContinuationsAsynchronously);
                var loopCts = CancellationTokenSource.CreateLinkedTokenSource(_disposeCts.Token);
                _eventLoopCts = loopCts;
                _eventLoopSessionId = sessionId;
                var generation = ++_eventLoopGeneration;
                InstallGlobalConnectionBaselineOwnerLocked(sessionId, generation, initialBaselineContribution);
                _eventLoopTask = Task.Run(() => RunEventLoopAsync(sessionId, generation, loopCts.Token), loopCts.Token);
            }
        }
        finally
        {
            _stateLock.Release();
        }
        if (retiredConnection.ConnectionEpoch > 0)
        {
            RetireTranscriptAcquisitionsForConnection(retiredConnection);
        }
        retiredPendingActivityTimer?.Dispose();
    }

    private async Task StartGlobalEventSubscriptionIfNeededAsync(
        OpenCodeGlobalEventHub globalEventHub,
        OpenCodeSessionChangeKind initialBaselineContribution,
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
        RuntimeEventConnectionOwnership retiredConnection = default;
        var receiptChangeKind = OpenCodeSessionChangeKind.None;
        ITimer? retiredPendingActivityTimer = null;
        OpenCodeGlobalEventSubscription? oldSubscription = null;
        await _eventApplicationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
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
                        InstallGlobalConnectionBaselineOwnerLocked(
                            sessionId,
                            _eventLoopGeneration,
                            initialBaselineContribution);
                        return;
                    }

                    if (_eventConnectionEpoch > 0 && !_eventConnectionRetired)
                    {
                        retiredConnection = new RuntimeEventConnectionOwnership(_eventLoopGeneration, _eventConnectionEpoch);
                        var retirement = MutatePublicStateUnderLock(
                            () => RetireConnectionOwnedWorkUnderStateLock(retiredConnection));
                        retiredPendingActivityTimer = retirement.Result;
                        receiptChangeKind = retirement.ChangeKind;
                    }
                }
            }
            finally
            {
                _stateLock.Release();
            }

            // Do not publish the replaced owner. The new owner's mandatory baseline
            // publishes the current transcript and tool-activity projection.
            _ = receiptChangeKind;

            await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                lock (_eventLoopSync)
                {
                    if (retiredConnection.ConnectionEpoch > 0
                        && retiredConnection.EventLoopGeneration == _eventLoopGeneration
                        && retiredConnection.ConnectionEpoch == _eventConnectionEpoch)
                    {
                        _eventConnectionRetired = true;
                    }
                    _eventLoopCts?.Cancel();
                    CloseEventWritePermitLocked();
                    oldSubscription = _globalEventSubscription;
                    loopCts = CancellationTokenSource.CreateLinkedTokenSource(_disposeCts.Token, cancellationToken);
                    _eventLoopCts = loopCts;
                    _eventLoopSessionId = sessionId;
                    generation = ++_eventLoopGeneration;
                    InstallGlobalConnectionBaselineOwnerLocked(sessionId, generation, initialBaselineContribution);
                    _globalEventSubscription = null;
                    _eventLoopTask = null;
                }
            }
            finally
            {
                _stateLock.Release();
            }
        }
        finally
        {
            _eventApplicationLock.Release();
        }

        if (retiredConnection.ConnectionEpoch > 0)
        {
            RetireTranscriptAcquisitionsForConnection(retiredConnection);
        }
        retiredPendingActivityTimer?.Dispose();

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
                loopCts.Token,
                connectionEpoch => CloseEventWritePermit(sessionId, generation, connectionEpoch)).ConfigureAwait(false);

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

            PublishCommittedProjectionChange(
                OpenCodeSessionChangeKind.None,
                new RuntimeEventConnectionOwnership(generation, 1),
                sessionId,
                completesInitialBaseline: true);
            CancelGlobalConnectionBaselineOwner(sessionId, generation);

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
            RuntimeEventConnectionOwnership connectionOwnership;
            lock (_eventLoopSync)
            {
                if (!IsCurrentEventLoopSession(sessionId, generation)
                    || !ReferenceEquals(_globalEventSubscription, subscription)
                    || _eventConnectionEpoch <= 0)
                {
                    return;
                }

                connectionOwnership = new RuntimeEventConnectionOwnership(generation, _eventConnectionEpoch);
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
                    expectation: new RuntimeTerminalBoundaryExpectation(
                        EventLoopGeneration: generation,
                        ConnectionEpoch: connectionOwnership.ConnectionEpoch),
                    notificationOwnership: connectionOwnership,
                    closeEventLoop: true,
                    admitRetiredConnectionOwner: true).ConfigureAwait(false))
            {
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
        bool terminalIntentAlreadyRegistered = false,
        OpenCodeSessionChangeKind additionalNotificationKind = OpenCodeSessionChangeKind.None,
        RuntimeEventConnectionOwnership? notificationOwnership = null,
        bool closeEventLoop = false,
        bool admitRetiredConnectionOwner = false)
    {
        var terminalIntentRegistered = terminalIntentAlreadyRegistered;
        var terminalBoundaryLockAcquired = false;
        var mutationLockAcquired = false;
        var applicationLockAcquired = false;
        var terminalVisibleChangeKind = OpenCodeSessionChangeKind.None;
        RuntimeEventConnectionOwnership? retiredConnection = null;
        ITimer? retiredPendingActivityTimer = null;
        OpenCodeGlobalEventSubscription? subscriptionToDispose = null;
        var terminalLatched = false;
        var selectedRegionOwnerDrain = Task.CompletedTask;
        try
        {
            if (!terminalIntentRegistered)
            {
                if (!IsTerminalBoundaryExpectationCurrent(
                        expectedSessionId,
                        expectation,
                        admitRetiredConnectionOwner))
                {
                    return false;
                }

                Interlocked.Increment(ref _terminalBoundaryIntentCount);
                terminalIntentRegistered = true;
            }

            if (!mutationLockAlreadyHeld)
            {
                try
                {
                    await _sessionMutationLock.WaitAsync(_disposeCts.Token).ConfigureAwait(false);
                    mutationLockAcquired = true;
                }
                catch (OperationCanceledException) when (_disposeCts.IsCancellationRequested)
                {
                    return false;
                }
            }

            try
            {
                await _terminalBoundaryLock.WaitAsync(_disposeCts.Token).ConfigureAwait(false);
                terminalBoundaryLockAcquired = true;
            }
            catch (OperationCanceledException) when (_disposeCts.IsCancellationRequested)
            {
                return false;
            }

            await _eventApplicationLock.WaitAsync(CancellationToken.None).ConfigureAwait(false);
            applicationLockAcquired = true;
            var terminalCommit = await MutatePublicStateAsync(
                () =>
                {
                if (!IsTerminalBoundaryExpectationCurrent(
                        expectedSessionId,
                        expectation,
                        admitRetiredConnectionOwner)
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
                },
                CancellationToken.None).ConfigureAwait(false);
            if (!terminalCommit.Result)
            {
                return false;
            }
            terminalVisibleChangeKind |= terminalCommit.ChangeKind;

            var notificationKind = (additionalNotificationKind & OpenCodeSessionChangeKind.SessionCatalog)
                | terminalVisibleChangeKind;

            if (closeEventLoop && notificationOwnership is { } retiringOwnership)
            {
                var receiptChangeKind = OpenCodeSessionChangeKind.None;
                if (IsCurrentEventConnectionOwnership(expectedSessionId!, retiringOwnership))
                {
                    await _stateLock.WaitAsync(CancellationToken.None).ConfigureAwait(false);
                    try
                    {
                        EnsureCurrentEventConnectionOwnership(expectedSessionId!, retiringOwnership);
                        var retirement = MutatePublicStateUnderLock(
                            () => RetireConnectionOwnedWorkUnderStateLock(retiringOwnership));
                        retiredPendingActivityTimer = retirement.Result;
                        receiptChangeKind = retirement.ChangeKind;
                    }
                    finally
                    {
                        _stateLock.Release();
                    }
                }

                await _stateLock.WaitAsync(CancellationToken.None).ConfigureAwait(false);
                try
                {
                    var liveOwnership = IsCurrentEventConnectionOwnership(expectedSessionId!, retiringOwnership);
                    if (!liveOwnership
                        && !(admitRetiredConnectionOwner
                            && IsCurrentRetiredEventConnectionNotification(expectedSessionId!, retiringOwnership)))
                    {
                        return false;
                    }
                    lock (_eventLoopSync)
                    {
                        CloseEventWritePermitLocked();
                        _eventConnectionRetired = true;
                        _eventLoopCts?.Cancel();
                        subscriptionToDispose = _globalEventSubscription;
                        _globalEventSubscription = null;
                    }
                    if (liveOwnership)
                    {
                        retiredConnection = retiringOwnership;
                    }
                }
                finally
                {
                    _stateLock.Release();
                }

                notificationKind |= receiptChangeKind;
            }
            else if (closeEventLoop)
            {
                subscriptionToDispose = DetachEventLoopForSessionChange();
            }

            if (notificationOwnership is { } validatedOwnership)
            {
                var admitRetiredNotification = closeEventLoop;
                if (!IsCurrentEventConnectionOwnership(expectedSessionId!, validatedOwnership)
                    && !(admitRetiredNotification
                        && IsCurrentRetiredEventConnectionNotification(expectedSessionId!, validatedOwnership)))
                {
                    return false;
                }
            }

            if (notificationOwnership is { } ownedNotification)
            {
                PublishCommittedProjectionChange(notificationKind, ownedNotification, expectedSessionId);
            }
            else
            {
                NotifyChanged(notificationKind);
            }

            // Terminal state must be observable before pending presentation demand is
            // settled, while settlement clears Loading before continuations resume.
            var regionRetirementCommit = await MutatePublicStateAsync(
                () => RetireSelectedRegionDemand(),
                CancellationToken.None).ConfigureAwait(false);
            selectedRegionOwnerDrain = regionRetirementCommit.Result;
            var regionRetirementChangeKind = regionRetirementCommit.ChangeKind;
            if (regionRetirementChangeKind != OpenCodeSessionChangeKind.None)
            {
                if (notificationOwnership is { } regionOwnership)
                {
                    PublishCommittedProjectionChange(regionRetirementChangeKind, regionOwnership, expectedSessionId);
                }
                else
                {
                    NotifyChanged(regionRetirementChangeKind);
                }
            }
            terminalLatched = true;

        }
        finally
        {
            if (applicationLockAcquired)
            {
                _eventApplicationLock.Release();
            }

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

            if (retiredConnection is { } retiredOwnership)
            {
                RetireTranscriptAcquisitionsForConnection(retiredOwnership);
                MarkMandatoryTranscriptBaselinePending();
            }
            retiredPendingActivityTimer?.Dispose();
            if (subscriptionToDispose is not null
                && !QueueTerminalSubscriptionDisposal(subscriptionToDispose))
            {
                try
                {
                    await subscriptionToDispose.DisposeAsync().ConfigureAwait(false);
                }
                catch
                {
                }
            }
        }

        if (terminalLatched)
        {
            try
            {
                await selectedRegionOwnerDrain.ConfigureAwait(false);
            }
            catch
            {
            }
        }

        return terminalLatched;
    }

    private bool IsTerminalBoundaryExpectationCurrent(
        string? expectedSessionId,
        RuntimeTerminalBoundaryExpectation expectation,
        bool admitRetiredConnectionOwner = false)
    {
        lock (_eventLoopSync)
        {
            return !_disposed
                   && Volatile.Read(ref _disposeStarted) == 0
                    && (expectation.EventLoopGeneration is null
                        || expectation.EventLoopGeneration == _eventLoopGeneration)
                    && (expectation.ConnectionEpoch is null
                        || expectation.ConnectionEpoch > 0
                        && expectation.ConnectionEpoch == _eventConnectionEpoch
                        && (!_eventConnectionRetired || admitRetiredConnectionOwner))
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
        CancelGlobalConnectionBaselineOwner();
        CancelAllChildTaskAcquisition();
        _childTaskParentGeneration++;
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
        _retiredSubmittedPromptSourceMessageIds.Clear();
        ClearActivePendingSubmittedPromptProvisionalAlias();
        _livePendingApproval = null;
        _livePendingQuestion = null;
        _routeChildSessionReferences = Array.Empty<OpenCodeSessionReference>();
        _restoredPendingApproval = null;
        _restoredPendingQuestion = null;
        lock (_interactionResponseSync)
        {
            _attemptedInteractionResponses.Clear();
            _interactionRequestRevisions.Clear();
        }

        ClearChildTaskActivitySummaries();
        TodoItems = Array.Empty<OpenCodeTodoItem>();
        ClearTrackedStagedContexts();
        ClearVerifiedCompletedTaskReceipts();
        ClearRoutedChildPendingState();
        RebuildCombinedState(activeSessionDeleted: true);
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

            _ = await TryLatchTerminalBoundaryFailureAsync(
                expectedSessionId: null,
                error,
                activeSessionDeleted: false,
                expectation: new RuntimeTerminalBoundaryExpectation(
                    CatalogGeneration: generation,
                    RefreshGeneration: refreshGeneration),
                terminalIntentAlreadyRegistered: terminalIntentRegistered,
                additionalNotificationKind: OpenCodeSessionChangeKind.SessionCatalog).ConfigureAwait(false);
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
        RuntimeEventConnectionOwnership retiredOwnership = default;
        lock (_eventLoopSync)
        {
            if (_eventConnectionEpoch > 0)
            {
                retiredOwnership = new RuntimeEventConnectionOwnership(
                    _eventLoopGeneration,
                    _eventConnectionEpoch);
            }
            _eventLoopGeneration++;
            _eventLoopCts?.Cancel();
            CloseEventWritePermitLocked();
            _eventConnectionRetired = true;
            _perSessionConnectionReady.TrySetCanceled();
            _eventLoopCts = null;
            _eventLoopSessionId = null;
            subscription = _globalEventSubscription;
            _globalEventSubscription = null;
        }

        CancelGlobalConnectionBaselineOwner();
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

    private void RecordDiagnosticGlobalHubEvent(OpenCodeGlobalEventHubDiagnosticEvent diagnostic)
    {
        var currentSessionId = string.IsNullOrWhiteSpace(SessionId) ? null : SessionId;
        var relevance = diagnostic.GetRuntimeRelevance(_normalizedWorkspacePath, currentSessionId);
        if (!relevance.Record)
        {
            return;
        }

        var entry = new OpenCodeRuntimeDiagnosticEvent(
            Interlocked.Increment(ref _diagnosticSequence),
            DateTimeOffset.UtcNow,
            "global-hub",
            NormalizeDiagnosticMetadata(diagnostic.EventType),
            relevance.SessionMatched,
            NormalizeDiagnosticMetadata(diagnostic.Action) ?? string.Empty,
            null,
            null,
            null,
            null,
            ReceiveState: relevance.ReceiveState,
            RouteMode: "managed-global-event",
            SessionIdSource: diagnostic.SessionIdSource,
            PropertiesSessionUpperFieldPresent: diagnostic.PropertiesSessionUpperFieldPresent,
            PropertiesSessionLowerFieldPresent: diagnostic.PropertiesSessionLowerFieldPresent,
            ActiveSubscriptionMatched: relevance.ActiveSubscriptionMatched,
            DirectoryHeaderPresent: diagnostic.DirectoryHeaderPresent,
            DirectoryMatched: diagnostic.DirectoryMatched,
            GlobalEventLogicalByteCount: diagnostic.LogicalByteCount,
            GlobalEventPhysicalLineByteCount: diagnostic.PhysicalLineByteCount,
            GlobalEventType: ProjectGlobalHubEventType(diagnostic.EventType),
            GlobalEventAcquisitionMode: ProjectGlobalHubAcquisitionMode(diagnostic.AcquisitionMode),
            GlobalEventOutcome: ProjectGlobalHubOutcome(diagnostic.Outcome),
            GlobalEventTerminalClassification: ProjectGlobalHubTerminalClassification(diagnostic.TerminalClassification));
        lock (_diagnosticSync)
        {
            _diagnosticEvents.Enqueue(entry);
            while (_diagnosticEvents.Count > MaxDiagnosticEvents)
            {
                _diagnosticEvents.Dequeue();
            }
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
            return IsCurrentEventLoopSessionLocked(sessionId, generation);
        }
    }

    private long BeginPerSessionConnectionAttempt(string sessionId, long generation)
    {
        long epoch;
        lock (_eventLoopSync)
        {
            if (!IsCurrentEventLoopSessionLocked(sessionId, generation))
            {
                throw new OperationCanceledException("The OpenCode event connection belongs to a retired Runtime session generation.");
            }

            CloseEventWritePermitLocked();
            epoch = ++_perSessionConnectionEpoch;
            _eventConnectionGeneration = generation;
            _eventConnectionEpoch = epoch;
            _eventConnectionRetired = false;
        }
        return epoch;
    }

    private void BeginEventConnectionBaseline(string sessionId, long generation, long connectionEpoch)
    {
        lock (_eventLoopSync)
        {
            if (!IsCurrentEventLoopSessionLocked(sessionId, generation))
            {
                throw new OperationCanceledException("The OpenCode event connection belongs to a retired Runtime session generation.");
            }
            if (connectionEpoch <= 0
                || connectionEpoch < _eventConnectionEpoch
                || connectionEpoch == _eventConnectionEpoch
                && _eventConnectionRetired
                && _eventConnectionGeneration == generation)
            {
                throw new OperationCanceledException("The OpenCode server.connected fact belongs to a retired connection epoch.");
            }

            CloseEventWritePermitLocked();
            _eventConnectionGeneration = generation;
            _eventConnectionEpoch = connectionEpoch;
            _eventConnectionRetired = false;
        }

        MarkMandatoryTranscriptBaselinePending();
    }

    private void OpenEventWritePermit(string sessionId, long generation, long connectionEpoch)
    {
        lock (_eventLoopSync)
        {
            if (!IsCurrentEventLoopSessionLocked(sessionId, generation))
            {
                throw new OperationCanceledException("The OpenCode event baseline belongs to a retired Runtime session generation.");
            }

            if (generation != _eventConnectionGeneration
                || connectionEpoch != _eventConnectionEpoch
                || _eventConnectionRetired)
            {
                throw new OperationCanceledException("The OpenCode event baseline belongs to a retired connection epoch.");
            }

            _eventPermitGeneration = generation;
            _eventPermitEpoch = connectionEpoch;
        }
    }

    private void CloseEventWritePermit(string sessionId, long generation)
    {
        lock (_eventLoopSync)
        {
            if (IsCurrentEventLoopSessionLocked(sessionId, generation))
            {
                CloseEventWritePermitLocked();
            }
        }
    }

    private void CloseEventWritePermit(string sessionId, long generation, long connectionEpoch)
    {
        var retired = false;
        var ownership = default(RuntimeEventConnectionOwnership);
        var receiptChangeKind = OpenCodeSessionChangeKind.None;
        ITimer? retiredPendingActivityTimer = null;
        _eventApplicationLock.Wait();
        try
        {
            retired = TryBeginEventConnectionRetirement(
                sessionId,
                generation,
                connectionEpoch,
                out ownership);
            if (!retired)
            {
                return;
            }

            CancelGlobalConnectionBaselineOwner(ownership);
            _stateLock.Wait();
            try
            {
                if (IsCurrentRetiredEventConnectionNotification(sessionId, ownership))
                {
                    var retirement = MutatePublicStateUnderLock(
                        () => RetireConnectionOwnedWorkUnderStateLock(ownership));
                    retiredPendingActivityTimer = retirement.Result;
                    receiptChangeKind = retirement.ChangeKind;
                }
                else
                {
                    retired = false;
                }
            }
            finally
            {
                _stateLock.Release();
            }

            if (retired
                && receiptChangeKind != OpenCodeSessionChangeKind.None
                && IsCurrentRetiredEventConnectionNotification(sessionId, ownership))
            {
                PublishCommittedProjectionChange(receiptChangeKind, ownership, sessionId);
            }
        }
        finally
        {
            _eventApplicationLock.Release();
        }

        if (retired)
        {
            RetireTranscriptAcquisitionsForConnection(ownership);
            MarkMandatoryTranscriptBaselinePending();
        }
        retiredPendingActivityTimer?.Dispose();
    }

    private void RetireEventConnection(string sessionId, long generation, long? expectedConnectionEpoch = null)
    {
        var retired = false;
        var ownership = default(RuntimeEventConnectionOwnership);
        var receiptChangeKind = OpenCodeSessionChangeKind.None;
        ITimer? retiredPendingActivityTimer = null;
        _eventApplicationLock.Wait();
        try
        {
            retired = TryBeginEventConnectionRetirement(
                sessionId,
                generation,
                expectedConnectionEpoch,
                out ownership);
            if (!retired)
            {
                return;
            }

            CancelGlobalConnectionBaselineOwner(ownership);
            _stateLock.Wait();
            try
            {
                if (IsCurrentRetiredEventConnectionNotification(sessionId, ownership))
                {
                    var retirement = MutatePublicStateUnderLock(
                        () => RetireConnectionOwnedWorkUnderStateLock(ownership));
                    retiredPendingActivityTimer = retirement.Result;
                    receiptChangeKind = retirement.ChangeKind;
                }
                else
                {
                    retired = false;
                }
            }
            finally
            {
                _stateLock.Release();
            }

            if (retired
                && receiptChangeKind != OpenCodeSessionChangeKind.None
                && IsCurrentRetiredEventConnectionNotification(sessionId, ownership))
            {
                PublishCommittedProjectionChange(receiptChangeKind, ownership, sessionId);
            }
        }
        finally
        {
            _eventApplicationLock.Release();
        }

        if (retired)
        {
            RetireTranscriptAcquisitionsForConnection(ownership);
            MarkMandatoryTranscriptBaselinePending();
        }
        retiredPendingActivityTimer?.Dispose();
    }

    private bool TryBeginEventConnectionRetirement(
        string sessionId,
        long generation,
        long? expectedConnectionEpoch,
        out RuntimeEventConnectionOwnership ownership)
    {
        lock (_eventLoopSync)
        {
            ownership = new RuntimeEventConnectionOwnership(generation, _eventConnectionEpoch);
            if (!IsCurrentEventLoopSessionLocked(sessionId, generation)
                || generation != _eventConnectionGeneration
                || _eventConnectionEpoch <= 0
                || expectedConnectionEpoch is { } expected
                && expected != _eventConnectionEpoch
                || _eventConnectionRetired)
            {
                return false;
            }

            if (_eventPermitGeneration == generation
                && _eventPermitEpoch == _eventConnectionEpoch)
            {
                CloseEventWritePermitLocked();
            }
            _eventConnectionRetired = true;
            return true;
        }
    }

    private void CloseEventWritePermitLocked()
    {
        _eventPermitGeneration = 0;
        _eventPermitEpoch = 0;
    }

    private bool IsCurrentEventLoopSessionLocked(string sessionId, long generation)
    {
        return !_disposed
               && generation == _eventLoopGeneration
               && HasActiveSession
               && string.Equals(SessionId, sessionId, StringComparison.Ordinal);
    }

    private void EnsureCurrentEventWritePermitLocked(
        string expectedSessionId,
        RuntimeEventConnectionOwnership expectedOwnership)
    {
        if (!HasActiveSession
            || !string.Equals(SessionId, expectedSessionId, StringComparison.Ordinal)
            || expectedOwnership.EventLoopGeneration != _eventLoopGeneration
            || expectedOwnership.EventLoopGeneration != _eventConnectionGeneration
            || expectedOwnership.ConnectionEpoch <= 0
            || expectedOwnership.ConnectionEpoch != _eventConnectionEpoch
            || _eventPermitGeneration != expectedOwnership.EventLoopGeneration
            || _eventPermitEpoch != expectedOwnership.ConnectionEpoch
            || _eventConnectionRetired)
        {
            throw new InvalidOperationException("The captured OpenCode event connection no longer owns write admission; the mutation was not dispatched.");
        }
    }

    private RuntimeEventWriteAdmission CaptureCurrentEventWriteAdmission()
    {
        return CaptureCurrentEventWriteAdmission(SessionId);
    }

    private RuntimeEventWriteAdmission CaptureCurrentEventWriteAdmission(string expectedSessionId)
    {
        lock (_eventLoopSync)
        {
            var ownership = new RuntimeEventConnectionOwnership(
                _eventLoopGeneration,
                _eventConnectionEpoch);
            EnsureCurrentEventWritePermitLocked(expectedSessionId, ownership);
            return new RuntimeEventWriteAdmission(expectedSessionId, ownership);
        }
    }

    private RuntimeEventWriteAdmission CaptureEventWriteAdmission(
        string expectedSessionId,
        RuntimeEventConnectionOwnership expectedOwnership)
    {
        lock (_eventLoopSync)
        {
            EnsureCurrentEventWritePermitLocked(expectedSessionId, expectedOwnership);
            return new RuntimeEventWriteAdmission(expectedSessionId, expectedOwnership);
        }
    }

    private async Task<OpenCodeSessionChangeKind> ApplySessionInfoAsync(
        UpstreamSessionInfo sessionInfo,
        CancellationToken cancellationToken)
    {
        var commit = await MutatePublicStateAsync(
            () =>
            {
            if (!string.Equals(SessionId, sessionInfo.Id, StringComparison.Ordinal))
            {
                _refreshGeneration++;
            }

            SessionId = sessionInfo.Id;
            _shareUri = sessionInfo.ShareUri;
            ApplyAcceptedRevertCutoff(
                sessionInfo.RevertMessageId,
                sessionInfo.RevertPartId,
                out _);
            UpdateTitle(sessionInfo.Title);
            ClearRoutedChildPendingState();
            RebuildCombinedState();
            UpdateCapabilitiesFromMessages(Messages);
            Capabilities = ApplySessionScopedCapabilities(Capabilities);
            return true;
            },
            cancellationToken).ConfigureAwait(false);
        return commit.ChangeKind;
    }

    private void ApplyAcceptedRevertCutoff(
        string? messageId,
        string? partId,
        out bool admitRevertBaseline)
    {
        admitRevertBaseline = false;
        messageId = string.IsNullOrWhiteSpace(messageId) ? null : messageId;
        partId = string.IsNullOrWhiteSpace(partId) ? null : partId;
        var visibilityChanged = !string.Equals(_revertMessageId, messageId, StringComparison.Ordinal)
            || !string.Equals(_revertPartId, partId, StringComparison.Ordinal);
        var previousVisibleMarkerId = ApplyCatalogVisibility(_residentCompactionRegions).LastOrDefault()?.MarkerId;
        if (!string.Equals(_revertMessageId, messageId, StringComparison.Ordinal))
        {
            _revertMessagePosition = ResolveKnownPhysicalPosition(
                messageId,
                _liveMessages
                    .Concat(_selectedRegionResidentMessages)
                    .Concat(_selectedRegionPredecessorMessages)
                    .ToArray(),
                _residentCompactionRegions);
        }

        _revertMessageId = messageId;
        _revertPartId = partId;
        if (messageId is null)
        {
            _revertMessagePosition = null;
        }
        var currentVisibleMarkerId = ApplyCatalogVisibility(_residentCompactionRegions).LastOrDefault()?.MarkerId;
        if (visibilityChanged
            && (messageId is not null && _revertMessagePosition is null
                || !string.Equals(previousVisibleMarkerId, currentVisibleMarkerId, StringComparison.Ordinal)))
        {
            _ = MarkTranscriptBaselineRequired(
                retireSelectedRegion: false,
                mandatory: true);
            admitRevertBaseline = true;
        }
        else if (visibilityChanged)
        {
            SupersedeActiveTranscriptBaselineDemand();
        }
        ApplyTranscriptVisibility();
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
        var normalizedSessionId = sessionId.Trim();
        var sessionInfo = await LoadSessionInfoAsync(normalizedSessionId, cancellationToken).ConfigureAwait(false);
        if (!string.Equals(sessionInfo.Id, normalizedSessionId, StringComparison.Ordinal)
            || !IsSessionInfoInWorkspace(sessionInfo))
        {
            throw new InvalidOperationException($"OpenCode session '{sessionInfo.Id}' belongs to a different workspace.");
        }

        return sessionInfo;
    }

    private async Task<UpstreamSessionInfo> LoadSessionInfoAsync(CancellationToken cancellationToken)
    {
        return await LoadSessionInfoAsync(SessionId, cancellationToken).ConfigureAwait(false);
    }

    private async Task<UpstreamSessionInfo> LoadSessionInfoAsync(
        string sessionId,
        CancellationToken cancellationToken)
    {
        using var document = await SendAndReadDocumentAsync(HttpMethod.Get, $"/session/{sessionId}", null, cancellationToken).ConfigureAwait(false);
        return ParseSessionInfo(document.RootElement);
    }

    private async Task<(bool Complete, OpenCodeSessionChangeKind ChangedKind, bool RevertChanged, bool AdmitRevertBaseline, ITimer? PendingActivityTimer, bool DrainActivityInitializations)> TryApplySessionInfoFromPropertiesAsync(
        JsonElement properties,
        string expectedEventSessionId,
        RuntimeEventConnectionOwnership connectionOwnership,
        CancellationToken cancellationToken)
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

        ITimer? pendingChildTaskActivityTimer = null;
        var commit = await MutatePublicStateAsync(
            () =>
            {
            EnsureCurrentEventConnectionOwnership(expectedEventSessionId, connectionOwnership);
            var revertChanged = !string.Equals(_revertMessageId, parsed.RevertMessageId, StringComparison.Ordinal)
                || !string.Equals(_revertPartId, parsed.RevertPartId, StringComparison.Ordinal);
            if (revertChanged)
            {
                pendingChildTaskActivityTimer = InvalidatePendingChildTaskActivity();
                CancelAllChildTaskActivitySubscriptions();
            }
            _shareUri = parsed.ShareUri;
            ApplyAcceptedRevertCutoff(
                parsed.RevertMessageId,
                parsed.RevertPartId,
                out var admitRevertBaseline);
            RebuildCombinedState();
            UpdateCapabilitiesFromMessages(Messages);
            Capabilities = ApplySessionScopedCapabilities(Capabilities);
            UpdateTitle(parsed.Title);
            return (Complete: true, RevertChanged: revertChanged, AdmitRevertBaseline: admitRevertBaseline);
            },
            cancellationToken).ConfigureAwait(false);

        return (
            commit.Result.Complete,
            commit.ChangeKind,
            commit.Result.RevertChanged,
            commit.Result.AdmitRevertBaseline,
            pendingChildTaskActivityTimer,
            commit.Result.Complete);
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
                    RetireEventConnection(sessionId, generation);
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
            catch (InvalidDataException exception) when (!_disposed)
            {
                var terminal = new RuntimeTerminalEventException(
                    NormalizeRuntimeOwnedErrorText(exception.Message),
                    activeSessionDeleted: false);
                await LatchAndNotifyTerminalEventAsync(
                    sessionId,
                    generation,
                    terminal,
                    admitRetiredConnectionOwner: true).ConfigureAwait(false);
                return;
            }
            catch (DecoderFallbackException exception) when (!_disposed)
            {
                var terminal = new RuntimeTerminalEventException(
                    NormalizeRuntimeOwnedErrorText(exception.Message),
                    activeSessionDeleted: false);
                await LatchAndNotifyTerminalEventAsync(
                    sessionId,
                    generation,
                    terminal,
                    admitRetiredConnectionOwner: true).ConfigureAwait(false);
                return;
            }
            catch (Exception) when (!_disposed)
            {
                RetireEventConnection(sessionId, generation);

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
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        using var response = await SendEventStreamRequestAsync(request, cancellationToken).ConfigureAwait(false);
        var connectionEpoch = BeginPerSessionConnectionAttempt(sessionId, generation);

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var reader = new StreamReader(
            stream,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true),
            detectEncodingFromByteOrderMarks: false,
            bufferSize: 4_096,
            leaveOpen: true);
        var boundedReader = new BoundedSseLineReader(reader, 1_048_576);
        var builder = new StringBuilder();
        var deliveries = Channel.CreateUnbounded<AdvancedSelectedEventDelivery>(new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = true,
            AllowSynchronousContinuations = false,
        });
        using var applicationCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var connectionAdmission = new TaskCompletionSource<long>(TaskCreationOptions.RunContinuationsAsynchronously);
        var applicationTask = ApplyAdvancedSelectedEventsAsync(
            deliveries.Reader,
            sessionId,
            generation,
            connectionAdmission,
            applicationCts);
        ExceptionDispatchInfo? readFailure = null;
        try
        {
            while (!applicationCts.IsCancellationRequested)
            {
                if (!IsCurrentEventLoopSession(sessionId, generation))
                {
                    break;
                }

                var line = await boundedReader.ReadLineAsync(applicationCts.Token).ConfigureAwait(false);
                if (line is null)
                {
                    break;
                }

                if (line.Length == 0)
                {
                    if (builder.Length > 0)
                    {
                        deliveries.Writer.TryWrite(new AdvancedSelectedEventDelivery(builder.ToString(), connectionEpoch));
                        builder = new StringBuilder();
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
        catch (OperationCanceledException) when (applicationTask.IsCompleted && !cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            readFailure = ExceptionDispatchInfo.Capture(exception);
        }
        finally
        {
            if (readFailure is null
                && !cancellationToken.IsCancellationRequested
                && !applicationCts.IsCancellationRequested
                && IsCurrentEventLoopSession(sessionId, generation)
                && !connectionAdmission.Task.IsCompleted
                && !applicationTask.IsCompleted)
            {
                readFailure = ExceptionDispatchInfo.Capture(
                    new InvalidDataException("OpenCode selected event stream ended before server.connected admission."));
            }
            RetireEventConnection(sessionId, generation, connectionEpoch);
            deliveries.Writer.TryComplete();
            applicationCts.Cancel();
        }

        try
        {
            await applicationTask.ConfigureAwait(false);
        }
        catch when (readFailure is not null)
        {
            readFailure.Throw();
            throw;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
        }

        readFailure?.Throw();
    }

    private async Task ApplyAdvancedSelectedEventsAsync(
        ChannelReader<AdvancedSelectedEventDelivery> reader,
        string sessionId,
        long generation,
        TaskCompletionSource<long> connectionAdmission,
        CancellationTokenSource applicationCts)
    {
        var receivedFirstEvent = false;
        try
        {
            await foreach (var firstDelivery in reader.ReadAllAsync().ConfigureAwait(false))
            {
                var pending = new List<AdvancedSelectedEventDelivery> { firstDelivery };
                while (reader.TryRead(out var queuedDelivery))
                {
                    pending.Add(queuedDelivery);
                }

                foreach (var delivery in pending)
                {
                    try
                    {
                        ValidateAdvancedSelectedEventPosition(delivery.Payload, receivedFirstEvent);
                        receivedFirstEvent = true;
                    }
                    catch (Exception exception) when (exception is not OperationCanceledException)
                    {
                        var terminalEvent = new RuntimeTerminalEventException(
                            NormalizeRuntimeOwnedErrorText(exception.Message),
                            activeSessionDeleted: false);
                        await LatchAndNotifyTerminalEventAsync(sessionId, generation, terminalEvent).ConfigureAwait(false);
                        throw terminalEvent;
                    }
                }

                var batch = new List<AdvancedSelectedEventDelivery>();
                OpenCodeSelectedEventCoalescer? run = null;
                foreach (var delivery in pending)
                {
                    if (run is not null && run.TryAppend(null, delivery.Payload, delivery.ConnectionEpoch))
                    {
                        batch[^1] = delivery;
                    }
                    else
                    {
                        if (run is not null)
                        {
                            batch[^1] = batch[^1] with { Payload = run.Finish() };
                        }
                        run = new OpenCodeSelectedEventCoalescer(null, delivery.Payload, delivery.ConnectionEpoch);
                        batch.Add(delivery);
                    }
                }
                batch[^1] = batch[^1] with { Payload = run!.Finish() };
                run = null;

                foreach (var delivery in batch)
                {
                    try
                    {
                        if (SelectedEventBeforeApplyForTestingAsync is { } beforeApply)
                        {
                            await beforeApply(delivery.Payload, applicationCts.Token).ConfigureAwait(false);
                        }

                        await HandleServerSentEventAsync(
                            delivery.Payload,
                            sessionId,
                            new RuntimeEventConnectionOwnership(generation, delivery.ConnectionEpoch),
                            applicationCts.Token,
                            acceptCompleteSelectedEvent: false).ConfigureAwait(false);
                        if (connectionAdmission.TrySetResult(delivery.ConnectionEpoch))
                        {
                            _perSessionConnectionReady.TrySetResult(delivery.ConnectionEpoch);
                        }
                    }
                    catch (RuntimeTerminalEventException terminalEvent)
                    {
                        await LatchAndNotifyTerminalEventAsync(sessionId, generation, terminalEvent).ConfigureAwait(false);
                        throw;
                    }
                    catch (Exception exception) when (exception is not OperationCanceledException)
                    {
                        var terminalEvent = new RuntimeTerminalEventException(
                            NormalizeRuntimeOwnedErrorText(exception.Message),
                            activeSessionDeleted: false);
                        await LatchAndNotifyTerminalEventAsync(sessionId, generation, terminalEvent).ConfigureAwait(false);
                        throw terminalEvent;
                    }
                }
            }

            if (!applicationCts.IsCancellationRequested && !receivedFirstEvent)
            {
                throw new InvalidDataException("OpenCode selected event stream ended before server.connected.");
            }
        }
        catch
        {
            applicationCts.Cancel();
            throw;
        }
    }

    private sealed record AdvancedSelectedEventDelivery(string Payload, long ConnectionEpoch);

    private static void ValidateAdvancedSelectedEventPosition(string payload, bool receivedFirstEvent)
    {
        using var document = JsonDocument.Parse(payload);
        ValidateNoDuplicateSelectedEventProperties(document.RootElement);
        if (document.RootElement.ValueKind != JsonValueKind.Object
            || !document.RootElement.TryGetProperty("type", out var typeProperty)
            || typeProperty.ValueKind != JsonValueKind.String
            || string.IsNullOrWhiteSpace(typeProperty.GetString()))
        {
            throw new InvalidDataException("OpenCode selected event stream emitted a malformed event envelope.");
        }

        var type = typeProperty.GetString();
        if (!receivedFirstEvent && !string.Equals(type, "server.connected", StringComparison.Ordinal))
        {
            throw new InvalidDataException("OpenCode selected event stream did not begin with server.connected.");
        }

        if (receivedFirstEvent && string.Equals(type, "server.connected", StringComparison.Ordinal))
        {
            throw new InvalidDataException("OpenCode selected event stream emitted duplicate server.connected.");
        }
    }

    private static void ValidateNoDuplicateSelectedEventProperties(JsonElement element)
    {
        var pending = new Stack<JsonElement>();
        pending.Push(element);
        while (pending.TryPop(out var current))
        {
            if (current.ValueKind == JsonValueKind.Object)
            {
                var names = new HashSet<string>(StringComparer.Ordinal);
                foreach (var property in current.EnumerateObject())
                {
                    if (!names.Add(property.Name))
                    {
                        throw new InvalidDataException($"OpenCode selected event stream repeated JSON property '{property.Name}'.");
                    }

                    pending.Push(property.Value);
                }
            }
            else if (current.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in current.EnumerateArray())
                {
                    pending.Push(item);
                }
            }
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
        CancellationToken cancellationToken)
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
            if ((int)statusCode is >= 400 and < 500)
            {
                throw new InvalidDataException(
                    $"OpenCode selected event projection was rejected with {(int)statusCode} ({reasonPhrase}).");
            }

            throw new HttpRequestException(
                $"OpenCode event stream returned {(int)statusCode} ({reasonPhrase}).",
                null,
                statusCode);
        }

        try
        {
            OpenCodeSelectedEventProjection.RequireAcknowledgement(response);
            if (response.Content.Headers.ContentType?.MediaType is not { } mediaType
                || !string.Equals(mediaType, "text/event-stream", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException("OpenCode selected event projection did not return text/event-stream.");
            }
        }
        catch
        {
            response.Dispose();
            throw;
        }

        return response;
    }

    private string CreateEventStreamPath(string sessionId)
    {
        return string.IsNullOrWhiteSpace(sessionId)
            ? throw new InvalidOperationException("The filtered OpenCode event stream requires an active session identity.")
            : OpenCodeSelectedEventProjection.AddToPath($"/event?sessionID={Uri.EscapeDataString(sessionId)}");
    }

    private async Task HandleServerSentEventAsync(
        string payload,
        string eventLoopSessionId,
        RuntimeEventConnectionOwnership connectionOwnership,
        CancellationToken cancellationToken,
        bool? managedGlobalDirectoryMatched = null,
        bool acceptCompleteSelectedEvent = false)
    {
        var generation = connectionOwnership.EventLoopGeneration;
        var connectionEpoch = connectionOwnership.ConnectionEpoch;
        var childTaskActivityGeneration = Interlocked.Read(ref _childTaskActivityGeneration);
        using var document = JsonDocument.Parse(payload, new JsonDocumentOptions
        {
            AllowTrailingCommas = false,
            CommentHandling = JsonCommentHandling.Disallow,
            MaxDepth = acceptCompleteSelectedEvent ? int.MaxValue : 64,
        });
        var root = document.RootElement;
        ValidateNoDuplicateSelectedEventProperties(root);
        if (!root.TryGetProperty("type", out var typeProperty) || typeProperty.ValueKind != JsonValueKind.String)
        {
            throw new InvalidDataException("OpenCode selected event envelope is missing a type.");
        }

        var type = typeProperty.GetString();
        if (string.IsNullOrWhiteSpace(type))
        {
            throw new InvalidDataException("OpenCode selected event envelope contains an invalid type.");
        }
        if (!OpenCodeSelectedEventProjection.SupportsAcknowledgedEventType(type))
        {
            throw new InvalidDataException($"OpenCode selected event projection emitted unsupported type '{type}'.");
        }

        var eventReceivedTimestamp = Stopwatch.GetTimestamp();
        if (type == "server.heartbeat")
        {
            return;
        }

        if (!string.Equals(type, "server.connected", StringComparison.Ordinal) && connectionEpoch > 0)
        {
            try
            {
                EnsureCurrentEventConnectionOwnership(
                    eventLoopSessionId,
                    connectionOwnership);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }

        if (!IsCurrentEventLoopSession(eventLoopSessionId, generation))
        {
            if (string.Equals(type, "server.connected", StringComparison.Ordinal))
            {
                throw new OperationCanceledException("The OpenCode connection admission belongs to a retired Runtime session generation.");
            }
            return;
        }

        var hasProperties = root.TryGetProperty("properties", out var properties) && properties.ValueKind == JsonValueKind.Object;
        if (hasProperties)
        {
            ValidateSelectedEventOwnership(type, properties);
        }
        var propertiesSessionIDPresent = hasProperties && properties.TryGetProperty("sessionID", out _);
        var propertiesSessionIdPresent = hasProperties && properties.TryGetProperty("sessionId", out _);
        var sessionIdSource = propertiesSessionIDPresent
            ? "properties.sessionID"
            : propertiesSessionIdPresent
                ? "properties.sessionId"
                : null;
        var sessionMatched = hasProperties && IsCurrentSessionEvent(type, properties);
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
                ? "session-event-filtered"
                : "managed-global-event",
            sessionIdSource,
            propertiesSessionIDPresent,
            propertiesSessionIdPresent,
            activeSubscriptionMatched: IsCurrentEventLoopSession(eventLoopSessionId, generation),
            directoryHeaderPresent: true,
            directoryMatched: _serverLease?.GlobalEventHub is null ? true : managedGlobalDirectoryMatched,
            receiveState: receiveState);

        EventOperatorAggregateStage? operatorAggregate = null;
        if (sessionMatched && IsPermissionSseEventType(type))
        {
            operatorAggregate = await LoadCurrentSessionOperatorAggregateAsync(
                loadApproval: true,
                expectedSessionId: eventLoopSessionId,
                connectionOwnership: connectionOwnership,
                cancellationToken: cancellationToken).ConfigureAwait(false);
        }
        else if (sessionMatched && IsQuestionSseEventType(type))
        {
            operatorAggregate = await LoadCurrentSessionOperatorAggregateAsync(
                loadApproval: false,
                expectedSessionId: eventLoopSessionId,
                connectionOwnership: connectionOwnership,
                cancellationToken: cancellationToken).ConfigureAwait(false);
        }

        Func<Task>? postApplicationDrain = null;
        await _eventApplicationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (type == "server.connected")
            {
                if (!hasProperties)
                {
                    throw new InvalidDataException("OpenCode selected server.connected event is missing properties.");
                }

                if (connectionEpoch <= 0)
                {
                    throw new InvalidDataException("OpenCode selected server.connected event has no connection/application owner.");
                }

                // Admission is the first application-lane transition for a delivered epoch.
                // Advanced SSE has already installed this exact attempt owner, so the same-owner
                // transition is intentionally idempotent there.
                BeginEventConnectionBaseline(eventLoopSessionId, generation, connectionEpoch);
                StartEventConnectionBaseline(
                    eventLoopSessionId,
                    generation,
                    connectionEpoch,
                    cancellationToken);
                return;
            }

            try
            {
                EnsureCurrentEventConnectionOwnership(eventLoopSessionId, connectionOwnership);
            }
            catch (OperationCanceledException)
            {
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
            if (IsSupportedSseEventType(type))
            {
                throw new InvalidDataException($"OpenCode selected {type} event is missing required properties.");
            }

            return;
        }

        if (!sessionMatched)
        {
            if (_serverLease?.GlobalEventHub is null)
            {
                throw new RuntimeTerminalEventException(
                    $"OpenCode advanced selected event '{type}' belongs to a different session than '{eventLoopSessionId}'.",
                    activeSessionDeleted: false);
            }

            if (parentChildSessionEventMatched)
            {
                Interlocked.Increment(ref _childrenRevision);
                QueueRefresh(
                    OpenCodeSessionChangeKind.Children | OpenCodeSessionChangeKind.SessionCatalog | OpenCodeSessionChangeKind.Capabilities,
                    "sse-parent-child-event",
                    CreateChildLifecycleReconcilePlan(),
                    eventLoopSessionId,
                    connectionOwnership,
                    cancellationToken);
            }

            if (parentChildOperatorEventMatched || parentChildOperatorEventCandidate)
            {
                // Parent-routed operator events refresh canonical child bindings and operator
                // truth before selecting an actionable routed request. Complete transcript
                // events remain the only event-driven body updates.
                var repairPlan = CreateRefreshPlan(RuntimeRefreshPlanKind.ChildOperatorRepair);
                if (IsPermissionSseEventType(type))
                {
                    QueueRefresh(
                        OpenCodeSessionChangeKind.Approval,
                        "sse-child-operator-event",
                        repairPlan,
                        eventLoopSessionId,
                        connectionOwnership,
                        cancellationToken);
                }
                else if (IsQuestionSseEventType(type))
                {
                    QueueRefresh(
                        OpenCodeSessionChangeKind.Question,
                        "sse-child-operator-event",
                        repairPlan,
                        eventLoopSessionId,
                        connectionOwnership,
                        cancellationToken);
                }
            }

            if (parentChildActivityEventMatched || parentChildActivityEventCandidate)
            {
                var childActivityChangeKind = await TryApplySafeChildTaskActivityAsync(
                    type,
                    properties,
                    parentChildActivityEventCandidate,
                    eventLoopSessionId,
                    generation,
                    childTaskActivityGeneration,
                    connectionOwnership,
                    cancellationToken).ConfigureAwait(false);
                if (childActivityChangeKind != OpenCodeSessionChangeKind.None)
                {
                    PublishCommittedProjectionChange(
                        childActivityChangeKind,
                        connectionOwnership,
                        eventLoopSessionId);
                }
            }

            return;
        }

        switch (type)
        {
            case "session.status":
                if (!TryParseUpstreamStatusFromProperties(properties, out var status))
                {
                    throw new InvalidDataException("OpenCode session.status event did not contain a complete canonical status fact.");
                }
                Interlocked.Increment(ref _statusRevision);
                var wasUpstreamBusy = _upstreamBusy;
                IReadOnlyList<ChangedObserverReservation>? pendingDeltaReservations = null;

                try
                {
                    var statusPreambleCommit = await MutatePublicStateAsync(
                        () =>
                        {
                            EnsureCurrentEventConnectionOwnership(eventLoopSessionId, connectionOwnership);
                            if (string.Equals(status.Type, "busy", StringComparison.OrdinalIgnoreCase))
                            {
                                _ = TryConfirmStagedContextConsumedOnProcessorBusy(connectionOwnership);
                                ObserveRunBusy();
                            }
                            return string.Equals(status.Type, "idle", StringComparison.OrdinalIgnoreCase)
                                && ObserveRunIdle();
                        },
                        cancellationToken).ConfigureAwait(false);
                    var deferIdlePreamblePublication = string.Equals(
                        status.Type,
                        "idle",
                        StringComparison.OrdinalIgnoreCase);
                    if (!deferIdlePreamblePublication)
                    {
                        PublishCommittedProjectionChange(
                            statusPreambleCommit.ChangeKind,
                            connectionOwnership,
                            eventLoopSessionId);
                    }

                    if (string.Equals(status.Type, "idle", StringComparison.OrdinalIgnoreCase))
                    {
                        var observedRunIdle = statusPreambleCommit.Result;
                        var pendingDeltaPublication = await DrainPendingStreamingDeltaPublicationAsync(
                            eventLoopSessionId,
                            connectionOwnership,
                            cancellationToken).ConfigureAwait(false);
                        if (!observedRunIdle && !wasUpstreamBusy
                            && State == OpenCodeSessionState.Ready
                            && statusPreambleCommit.ChangeKind == OpenCodeSessionChangeKind.None)
                        {
                            // Duplicate idle has no ordered suffix, but a drained transcript
                            // remains an observable fact and must still be published.
                            PublishCommittedProjectionChange(pendingDeltaPublication.ChangeKind,
                                connectionOwnership, eventLoopSessionId);
                            QueueRuntimeTerminalBoundaryCapture(pendingDeltaPublication.CaptureTerminalBoundary,
                                eventLoopSessionId, connectionOwnership, cancellationToken);
                            return;
                        }
                        if (pendingDeltaPublication.ChangeKind != OpenCodeSessionChangeKind.None)
                        {
                            pendingDeltaReservations = PublishCommittedProjectionChangeAndReserveAfterDequeue(
                                pendingDeltaPublication.ChangeKind,
                                eventLoopSessionId,
                                connectionOwnership);
                            QueueRuntimeTerminalBoundaryCapture(
                                pendingDeltaPublication.CaptureTerminalBoundary,
                                eventLoopSessionId,
                                connectionOwnership,
                                cancellationToken);
                        }
                        else
                        {
                            pendingDeltaReservations = ReserveChangedObserversAfterPendingDequeue(
                                eventLoopSessionId,
                                connectionOwnership);
                        }

                        if (!observedRunIdle
                            && !wasUpstreamBusy
                            && State == OpenCodeSessionState.Ready)
                        {
                            if (statusPreambleCommit.ChangeKind != OpenCodeSessionChangeKind.None
                                && pendingDeltaReservations is { Count: > 0 })
                            {
                                PublishChangedAfterDequeue(
                                    pendingDeltaReservations,
                                    statusPreambleCommit.ChangeKind,
                                    eventLoopSessionId,
                                    connectionOwnership);
                                pendingDeltaReservations = null;
                            }
                            else
                            {
                                PublishCommittedProjectionChange(
                                    statusPreambleCommit.ChangeKind,
                                    connectionOwnership,
                                    eventLoopSessionId);
                            }
                            return;
                        }
                    }

                    if (IsTerminalPromptErrorStatus(status))
                    {
                        await ApplyRuntimeTerminalPromptFailureAsync(
                            status.RetryMessage,
                            RuntimePromptTerminalKind.Error,
                            setLastError: true,
                            cancellationToken: cancellationToken,
                            deferPersistence: true,
                            expectedEventSessionId: eventLoopSessionId,
                            connectionOwnership: connectionOwnership).ConfigureAwait(false);
                        return;
                    }

                    var statusApplication = await ApplyUpstreamStatusAsync(
                        status,
                        cancellationToken,
                        eventLoopSessionId,
                        connectionOwnership).ConfigureAwait(false);
                    var sessionStatusChangeKind = statusPreambleCommit.ChangeKind | statusApplication.ChangeKind;
                    if (sessionStatusChangeKind != OpenCodeSessionChangeKind.None)
                    {
                        if (pendingDeltaReservations is { Count: > 0 })
                        {
                            PublishChangedAfterDequeue(
                                pendingDeltaReservations,
                                sessionStatusChangeKind,
                                eventLoopSessionId,
                                connectionOwnership);
                            pendingDeltaReservations = null;
                        }
                        else
                        {
                            PublishCommittedProjectionChange(
                                sessionStatusChangeKind,
                                connectionOwnership,
                                eventLoopSessionId);
                        }
                    }
                    QueueRuntimeTerminalBoundaryCapture(
                        statusApplication.CaptureTerminalBoundary,
                        eventLoopSessionId,
                        connectionOwnership,
                        cancellationToken);
                    return;
                }
                finally
                {
                    ReleaseChangedReservations(pendingDeltaReservations);
                }
            case "permission.asked":
            case "permission.replied":
                ObserveInteractionEvent(type, properties);
                await ApplyCurrentSessionOperatorAggregateAsync(
                    operatorAggregate!,
                    eventLoopSessionId,
                    connectionOwnership,
                    cancellationToken).ConfigureAwait(false);
                return;
            case "question.asked":
            case "question.replied":
            case "question.rejected":
                ObserveInteractionEvent(type, properties);
                await ApplyCurrentSessionOperatorAggregateAsync(
                    operatorAggregate!,
                    eventLoopSessionId,
                    connectionOwnership,
                    cancellationToken).ConfigureAwait(false);
                return;
            case "message.updated":
                var messageUpdate = await TryApplyMessageUpdatedAsync(
                        properties,
                        eventLoopSessionId,
                        connectionOwnership,
                        cancellationToken).ConfigureAwait(false);
                PublishCommittedProjectionChange(
                    messageUpdate.ChangeKind,
                    connectionOwnership,
                    eventLoopSessionId);
                if (!messageUpdate.Complete)
                {
                    throw new InvalidDataException("OpenCode message.updated event did not contain a complete applicable message fact.");
                }
                ObserveStagedAssistantCandidate(properties, connectionOwnership);
                var stagedMessageChangeKind = await ObserveStagedPromptMessageEvidenceAsync(
                    cancellationToken,
                    connectionOwnership,
                    properties.GetProperty("info")).ConfigureAwait(false);
                PublishCommittedProjectionChange(
                    stagedMessageChangeKind,
                    connectionOwnership,
                    eventLoopSessionId);
                var messageStatus = await ReapplyCurrentUpstreamStatusAsync(
                    cancellationToken,
                    eventLoopSessionId,
                    connectionOwnership).ConfigureAwait(false);
                PublishCommittedProjectionChange(
                    messageStatus.ChangeKind,
                    connectionOwnership,
                    eventLoopSessionId);
                QueueRuntimeTerminalBoundaryCapture(
                    messageUpdate.CaptureTerminalBoundary || messageStatus.CaptureTerminalBoundary,
                    eventLoopSessionId,
                    connectionOwnership,
                    cancellationToken);
                return;
            case "message.removed":
                var messageRemoval = await TryApplyMessageRemovedAsync(
                        properties,
                        eventLoopSessionId,
                        connectionOwnership,
                        cancellationToken).ConfigureAwait(false);
                PublishCommittedProjectionChange(
                    messageRemoval.ChangeKind,
                    connectionOwnership,
                    eventLoopSessionId);
                if (!messageRemoval.Complete)
                {
                    throw new InvalidDataException("OpenCode message.removed event did not contain a complete applicable removal fact.");
                }
                var messageRemovalStatus = await ReapplyCurrentUpstreamStatusAsync(
                    cancellationToken,
                    eventLoopSessionId,
                    connectionOwnership).ConfigureAwait(false);
                PublishCommittedProjectionChange(
                    messageRemovalStatus.ChangeKind,
                    connectionOwnership,
                    eventLoopSessionId);
                QueueRuntimeTerminalBoundaryCapture(
                    messageRemoval.CaptureTerminalBoundary || messageRemovalStatus.CaptureTerminalBoundary,
                    eventLoopSessionId,
                    connectionOwnership,
                    cancellationToken);
                return;
            case "message.part.updated":
                var partUpdate = await TryApplyPartUpdatedAsync(
                        properties,
                        eventLoopSessionId,
                        connectionOwnership,
                        cancellationToken).ConfigureAwait(false);
                PublishCommittedProjectionChange(
                    partUpdate.ChangeKind,
                    connectionOwnership,
                    eventLoopSessionId);
                if (!partUpdate.Complete)
                {
                    throw new InvalidDataException("OpenCode message.part.updated event did not contain a complete applicable part fact.");
                }
                var partStatus = await ReapplyCurrentUpstreamStatusAsync(
                    cancellationToken,
                    eventLoopSessionId,
                    connectionOwnership).ConfigureAwait(false);
                PublishCommittedProjectionChange(
                    partStatus.ChangeKind,
                    connectionOwnership,
                    eventLoopSessionId);
                if (partUpdate.QueueTaskMetadataRepair && _serverLease?.GlobalEventHub is not null)
                {
                    QueueRefresh(
                        OpenCodeSessionChangeKind.Children | OpenCodeSessionChangeKind.SessionCatalog | OpenCodeSessionChangeKind.Capabilities,
                        "task-metadata-missing",
                        CreateChildLifecycleReconcilePlan(),
                        eventLoopSessionId,
                        connectionOwnership,
                        cancellationToken);
                }
                QueueRuntimeTerminalBoundaryCapture(
                    partUpdate.CaptureTerminalBoundary || partStatus.CaptureTerminalBoundary,
                    eventLoopSessionId,
                    connectionOwnership,
                    cancellationToken);
                return;
            case "message.part.delta":
                var partDelta = await TryApplyPartDeltaAsync(
                        properties,
                        eventReceivedTimestamp,
                        eventLoopSessionId,
                        connectionOwnership,
                        cancellationToken).ConfigureAwait(false);
                if (partDelta.PublishImmediately)
                {
                    PublishCommittedProjectionChange(
                        partDelta.ChangeKind,
                        connectionOwnership,
                        eventLoopSessionId);
                    QueueRuntimeTerminalBoundaryCapture(
                        partDelta.CapturePendingTerminalBoundary,
                        eventLoopSessionId,
                        connectionOwnership,
                        cancellationToken);
                }
                else
                {
                    ScheduleStreamingDeltaFlush(eventLoopSessionId, connectionOwnership);
                }
                if (!partDelta.Complete)
                {
                    throw new InvalidDataException("OpenCode message.part.delta event did not contain a complete applicable delta fact.");
                }
                var deltaStatus = await ReapplyCurrentUpstreamStatusAsync(
                    cancellationToken,
                    eventLoopSessionId,
                    connectionOwnership).ConfigureAwait(false);
                PublishCommittedProjectionChange(
                    deltaStatus.ChangeKind,
                    connectionOwnership,
                    eventLoopSessionId);
                QueueRuntimeTerminalBoundaryCapture(
                    deltaStatus.CaptureTerminalBoundary,
                    eventLoopSessionId,
                    connectionOwnership,
                    cancellationToken);
                return;
            case "message.part.removed":
                var partRemoval = await TryApplyPartRemovedAsync(
                        properties,
                        eventLoopSessionId,
                        connectionOwnership,
                        cancellationToken).ConfigureAwait(false);
                PublishCommittedProjectionChange(
                    partRemoval.ChangeKind,
                    connectionOwnership,
                    eventLoopSessionId);
                if (!partRemoval.Complete)
                {
                    throw new InvalidDataException("OpenCode message.part.removed event did not contain a complete applicable removal fact.");
                }
                var partRemovalStatus = await ReapplyCurrentUpstreamStatusAsync(
                    cancellationToken,
                    eventLoopSessionId,
                    connectionOwnership).ConfigureAwait(false);
                PublishCommittedProjectionChange(
                    partRemovalStatus.ChangeKind,
                    connectionOwnership,
                    eventLoopSessionId);
                QueueRuntimeTerminalBoundaryCapture(
                    partRemoval.CaptureTerminalBoundary || partRemovalStatus.CaptureTerminalBoundary,
                    eventLoopSessionId,
                    connectionOwnership,
                    cancellationToken);
                return;
            case "session.updated":
                Interlocked.Increment(ref _sessionInfoRevision);
                var sessionInfoResult = await TryApplySessionInfoFromPropertiesAsync(
                    properties,
                    eventLoopSessionId,
                    connectionOwnership,
                    cancellationToken).ConfigureAwait(false);
                if (sessionInfoResult.DrainActivityInitializations)
                {
                    postApplicationDrain = async () =>
                    {
                        await DrainPendingChildTaskActivityTimerAsync(sessionInfoResult.PendingActivityTimer).ConfigureAwait(false);
                        await DrainChildTaskActivityInitializationsAsync().ConfigureAwait(false);
                    };
                }
                if (!sessionInfoResult.Complete)
                {
                    throw new InvalidDataException("OpenCode session.updated event did not contain a complete applicable session fact.");
                }

                PublishCommittedProjectionChange(
                    sessionInfoResult.ChangedKind,
                    connectionOwnership,
                    eventLoopSessionId);
                if (sessionInfoResult.AdmitRevertBaseline)
                {
                    AdmitRetainedTranscriptBaselineDemand(
                        eventLoopSessionId,
                        connectionOwnership);
                }
                return;
            case "todo.updated":
                Interlocked.Increment(ref _todoRevision);
                var todoChangeKind = await TryApplyTodoUpdatedAsync(
                        properties,
                        eventLoopSessionId,
                        connectionOwnership,
                        cancellationToken).ConfigureAwait(false);
                if (todoChangeKind is { } appliedTodoChangeKind)
                {
                    PublishCommittedProjectionChange(
                        appliedTodoChangeKind,
                        connectionOwnership,
                        eventLoopSessionId);
                    return;
                }

                throw new InvalidDataException("OpenCode todo.updated event did not contain a complete applicable todo fact.");
            case "session.created":
                if (_serverLease?.GlobalEventHub is null)
                {
                    return;
                }
                Interlocked.Increment(ref _childrenRevision);
                QueueRefresh(
                    OpenCodeSessionChangeKind.Children | OpenCodeSessionChangeKind.Capabilities,
                    "sse-event",
                    CreateChildLifecycleReconcilePlan(),
                    eventLoopSessionId,
                    connectionOwnership,
                    cancellationToken);
                return;
            case "session.deleted":
                throw new RuntimeTerminalEventException(ActiveSessionDeletedError, activeSessionDeleted: true);
            case "compaction.catalog.changed":
                await AdmitCompactionCatalogRefreshAsync(eventLoopSessionId, connectionOwnership, cancellationToken).ConfigureAwait(false);
                return;
            case "session.compacted":
                return;
            case "session.error":
                var errorText = ExtractPromptErrorText(properties);
                if (IsCancelledRunAbortError(properties))
                {
                    var cancelledPreambleCommit = await MutatePublicStateAsync(
                        () =>
                        {
                            EnsureCurrentEventConnectionOwnership(eventLoopSessionId, connectionOwnership);
                            SettleStagedPromptReceiptOnTerminalRunEvidence(connectionOwnership);
                            _terminalPhase = RuntimeTerminalPhase.Closed;
                            _upstreamBusy = false;
                            _retryAttempt = null;
                            _retryMessage = null;
                            return true;
                        },
                        cancellationToken).ConfigureAwait(false);
                    PublishCommittedProjectionChange(
                        cancelledPreambleCommit.ChangeKind,
                        connectionOwnership,
                        eventLoopSessionId);
                    var cancelledStatusApplication = await ApplyUpstreamStatusAsync(
                        IdleStatus,
                        cancellationToken,
                        eventLoopSessionId,
                        connectionOwnership).ConfigureAwait(false);
                    PublishCommittedProjectionChange(
                        cancelledStatusApplication.ChangeKind,
                        connectionOwnership,
                        eventLoopSessionId);
                    QueueRuntimeTerminalBoundaryCapture(
                        cancelledStatusApplication.CaptureTerminalBoundary,
                        eventLoopSessionId,
                        connectionOwnership,
                        cancellationToken);
                    return;
                }

                var runErrorCommit = await MutatePublicStateAsync(
                    () =>
                    {
                        EnsureCurrentEventConnectionOwnership(eventLoopSessionId, connectionOwnership);
                        var observedRunError = ObserveRunError();
                        SettleStagedPromptReceiptOnTerminalRunEvidence(connectionOwnership);
                        return observedRunError;
                    },
                    cancellationToken).ConfigureAwait(false);
                if (runErrorCommit.Result)
                {
                    PublishCommittedProjectionChange(
                        runErrorCommit.ChangeKind,
                        connectionOwnership,
                        eventLoopSessionId);
                    await ApplyRuntimeTerminalPromptFailureAsync(
                        errorText,
                        RuntimePromptTerminalKind.Error,
                        setLastError: true,
                        cancellationToken: cancellationToken,
                        deferPersistence: true,
                        expectedEventSessionId: eventLoopSessionId,
                        connectionOwnership: connectionOwnership).ConfigureAwait(false);
                }
                else
                {
                    var commit = await MutatePublicStateAsync(
                        () =>
                        {
                            EnsureCurrentEventConnectionOwnership(eventLoopSessionId, connectionOwnership);
                            LastError = NormalizeRuntimeOwnedErrorText(errorText);
                            return true;
                        },
                        cancellationToken).ConfigureAwait(false);
                    PublishCommittedProjectionChange(
                        runErrorCommit.ChangeKind | commit.ChangeKind,
                        connectionOwnership,
                        eventLoopSessionId);
                }
                return;
            default:
                throw new InvalidDataException($"OpenCode selected event projection type '{type}' has no Runtime dispatch owner.");
        }
        }
        finally
        {
            _eventApplicationLock.Release();
            if (postApplicationDrain is not null)
            {
                await postApplicationDrain().ConfigureAwait(false);
            }
        }
    }

    private static void ValidateSelectedEventOwnership(string type, JsonElement properties)
    {
        if (type is "server.connected" or "server.heartbeat" or "server.instance.disposed" or "global.disposed")
        {
            return;
        }

        if (properties.TryGetProperty("sessionId", out _)
            || GetOptionalString(properties, "sessionID") is not { Length: > 0 } owner)
        {
            throw new InvalidDataException($"OpenCode selected {type} event omitted canonical sessionID ownership.");
        }

        JsonElement nested;
        string? nestedOwner = null;
        if (properties.TryGetProperty("info", out nested) && nested.ValueKind == JsonValueKind.Object)
        {
            nestedOwner = type == "session.updated"
                ? GetOptionalString(nested, "id")
                : GetOptionalString(nested, "sessionID");
        }
        else if (properties.TryGetProperty("part", out nested) && nested.ValueKind == JsonValueKind.Object)
        {
            nestedOwner = GetOptionalString(nested, "sessionID");
        }

        if (nestedOwner is not null && !string.Equals(nestedOwner, owner, StringComparison.Ordinal))
        {
            throw new InvalidDataException($"OpenCode selected {type} event contains contradictory nested ownership.");
        }
    }

    private async Task AdmitCompactionCatalogRefreshAsync(
        string expectedEventSessionId,
        RuntimeEventConnectionOwnership connectionOwnership,
        CancellationToken eventCancellationToken)
    {
        var commit = await MutatePublicStateAsync(
            () =>
            {
                EnsureCurrentEventConnectionOwnership(expectedEventSessionId, connectionOwnership);
                return MarkTranscriptBaselineRequired(retireSelectedRegion: true);
            },
            eventCancellationToken).ConfigureAwait(false);
        var shouldAdmit = commit.Result;
        PublishCommittedProjectionChange(
            commit.ChangeKind,
            connectionOwnership,
            expectedEventSessionId);
        if (!shouldAdmit)
        {
            return;
        }

        _ = ObserveTranscriptBaselineDemandAsync(
            expectedEventSessionId,
            connectionOwnership,
            eventCancellationToken);
    }

    private void AdmitRetainedTranscriptBaselineDemand(
        string expectedEventSessionId,
        RuntimeEventConnectionOwnership connectionOwnership)
    {
        _ = ObserveTranscriptBaselineDemandAsync(
            expectedEventSessionId,
            connectionOwnership,
            _disposeCts.Token);
    }

    private async Task ObserveTranscriptBaselineDemandAsync(
        string expectedEventSessionId,
        RuntimeEventConnectionOwnership connectionOwnership,
        CancellationToken eventCancellationToken)
    {
        try
        {
            _ = await GetOrStartTranscriptBaselineAcquisitionAsync(
                expectedEventSessionId,
                eventCancellationToken).ConfigureAwait(false);
            EnsureCurrentEventConnectionOwnership(expectedEventSessionId, connectionOwnership);
        }
        catch (OperationCanceledException) when (
            eventCancellationToken.IsCancellationRequested
            || !IsCurrentEventConnectionOwnership(expectedEventSessionId, connectionOwnership))
        {
        }
        catch (Exception exception)
        {
            var terminal = new RuntimeTerminalEventException(
                NormalizeRuntimeOwnedErrorText(exception.Message),
                activeSessionDeleted: false);
            await LatchAndNotifyTerminalEventAsync(
                expectedEventSessionId,
                connectionOwnership.EventLoopGeneration,
                terminal,
                connectionOwnership.ConnectionEpoch).ConfigureAwait(false);
        }
    }

    private async Task<EventOperatorAggregateStage> LoadCurrentSessionOperatorAggregateAsync(
        bool loadApproval,
        string expectedSessionId,
        RuntimeEventConnectionOwnership connectionOwnership,
        CancellationToken cancellationToken)
    {
        var sessionId = SessionId;
        var refreshGeneration = Interlocked.Read(ref _refreshGeneration);
        var operatorRevision = Interlocked.Read(ref _operatorStateRevision);
        EnsureCurrentEventConnectionOwnership(expectedSessionId, connectionOwnership);
        var approval = loadApproval
            ? await LoadPendingApprovalAsync(cancellationToken).ConfigureAwait(false)
            : null;
        var question = loadApproval
            ? null
            : await LoadPendingQuestionAsync(cancellationToken).ConfigureAwait(false);
        EnsureCurrentEventConnectionOwnership(expectedSessionId, connectionOwnership);

        return new EventOperatorAggregateStage(
            sessionId,
            refreshGeneration,
            operatorRevision,
            connectionOwnership,
            loadApproval,
            approval,
            question);
    }

    private async Task ApplyCurrentSessionOperatorAggregateAsync(
        EventOperatorAggregateStage stage,
        string expectedSessionId,
        RuntimeEventConnectionOwnership connectionOwnership,
        CancellationToken cancellationToken)
    {
        var captureTerminalBoundary = false;
        var commit = await MutatePublicStateAsync(
            () =>
            {
            EnsureCurrentEventConnectionOwnership(expectedSessionId, connectionOwnership);
            if (!string.Equals(SessionId, stage.SessionId, StringComparison.Ordinal)
                || stage.ConnectionOwnership != connectionOwnership
                || _refreshGeneration != stage.RefreshGeneration
                || _operatorStateRevision != stage.OperatorRevision)
            {
                return false;
            }

            if (stage.Approval is not null)
            {
                _livePendingApproval = stage.Approval.Active;
                _liveRoutedChildPendingApprovals = SelectRoutableChildApprovals(stage.Approval.Requests);
                UpdateInteractionRequestRevisions(stage.Approval.Requests, questions: null);
            }
            else if (stage.Question is not null)
            {
                _livePendingQuestion = stage.Question.Active;
                _liveRoutedChildPendingQuestions = SelectRoutableChildQuestions(stage.Question.Requests);
                UpdateInteractionRequestRevisions(approvals: null, questions: stage.Question.Requests);
            }

            _operatorStateRevision++;
            RebuildCombinedState();
            ApplyStatus(
                GetCurrentUpstreamStatus(),
                out _,
                out captureTerminalBoundary,
                expectedSessionId,
                connectionOwnership);
            return true;
            },
            cancellationToken).ConfigureAwait(false);
        if (!commit.Result)
        {
            return;
        }
        var changedKind = commit.ChangeKind;

        if (changedKind != OpenCodeSessionChangeKind.None)
        {
            PublishCommittedProjectionChange(changedKind, connectionOwnership, expectedSessionId);
        }
        QueueRuntimeTerminalBoundaryCapture(
            captureTerminalBoundary,
            expectedSessionId,
            connectionOwnership,
            cancellationToken);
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
        return OpenCodeSelectedEventProjection.SupportsAcknowledgedEventType(type);
    }

    private async Task HandleGlobalEventDeliveryAsync(
        OpenCodeGlobalEventDelivery delivery,
        string eventLoopSessionId,
        long generation,
        CancellationToken cancellationToken)
    {
        RuntimeTerminalEventException? terminalEvent = null;
        if (SelectedEventBeforeApplyForTestingAsync is { } beforeApply)
        {
            await beforeApply(delivery.PayloadJson, cancellationToken).ConfigureAwait(false);
        }

        var connectionOwnership = new RuntimeEventConnectionOwnership(generation, delivery.ConnectionEpoch);
        var isConnectionAdmission = string.Equals(delivery.EventType, "server.connected", StringComparison.Ordinal);
        if (!IsCurrentEventLoopSession(eventLoopSessionId, generation))
        {
            if (isConnectionAdmission)
            {
                throw new OperationCanceledException("The managed OpenCode connection admission belongs to a retired Runtime session generation.");
            }
            return;
        }

        if (_terminalRuntimeFailure is not null)
        {
            if (isConnectionAdmission)
            {
                throw new OperationCanceledException("The managed OpenCode connection admission reached a terminal Runtime.");
            }
            return;
        }

        if (!isConnectionAdmission)
        {
            try
            {
                EnsureCurrentEventConnectionOwnership(eventLoopSessionId, connectionOwnership);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }

        if (delivery.DiagnosticOnly)
        {
            RecordDiagnosticEvent("global-sse", null, null, "ignored-sync", null, null, null, delivery.PayloadJson);
            return;
        }

        if (delivery.ParentRouteRetraction)
        {
            await _eventApplicationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                EnsureCurrentEventConnectionOwnership(eventLoopSessionId, connectionOwnership);
                QueueRefresh(
                    OpenCodeSessionChangeKind.Children
                    | OpenCodeSessionChangeKind.ToolActivity
                    | OpenCodeSessionChangeKind.Approval
                    | OpenCodeSessionChangeKind.Question
                    | OpenCodeSessionChangeKind.State,
                    "child-route-retracted",
                    CreateRefreshPlan(RuntimeRefreshPlanKind.TargetedChildren),
                    eventLoopSessionId,
                    connectionOwnership,
                    cancellationToken);
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                _eventApplicationLock.Release();
            }
            return;
        }

        try
        {
            await HandleServerSentEventAsync(
                delivery.PayloadJson,
                eventLoopSessionId,
                connectionOwnership,
                cancellationToken,
                delivery.DirectoryMatched,
                acceptCompleteSelectedEvent: delivery.AcceptCompleteSelectedEvent).ConfigureAwait(false);
        }
        catch (RuntimeTerminalEventException exception)
        {
            terminalEvent = exception;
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
        RuntimeTerminalEventException terminalEvent,
        long? connectionEpoch = null,
        bool admitRetiredConnectionOwner = false)
    {
        var ownedConnection = new RuntimeEventConnectionOwnership(
            eventLoopGeneration,
            connectionEpoch ?? CaptureCurrentEventConnectionEpoch());
        _ = await TryLatchTerminalBoundaryFailureAsync(
            eventLoopSessionId,
            terminalEvent.Message,
            terminalEvent.ActiveSessionDeleted,
            expectation: new RuntimeTerminalBoundaryExpectation(
                EventLoopGeneration: eventLoopGeneration,
                ConnectionEpoch: ownedConnection.ConnectionEpoch),
            notificationOwnership: ownedConnection,
            closeEventLoop: true,
            admitRetiredConnectionOwner: admitRetiredConnectionOwner).ConfigureAwait(false);
    }

    private long CaptureCurrentEventConnectionEpoch()
    {
        lock (_eventLoopSync)
        {
            return _eventConnectionEpoch;
        }
    }

    private RuntimeEventConnectionOwnership CaptureCurrentEventConnectionOwnership()
    {
        lock (_eventLoopSync)
        {
            if (_eventConnectionGeneration != _eventLoopGeneration
                || _eventConnectionEpoch <= 0
                || _eventConnectionRetired)
            {
                throw new OperationCanceledException("The OpenCode event connection has no live application owner.");
            }
            return new RuntimeEventConnectionOwnership(_eventLoopGeneration, _eventConnectionEpoch);
        }
    }

    private void EnsureCurrentEventConnectionOwnership(
        string expectedSessionId,
        RuntimeEventConnectionOwnership ownership)
    {
        lock (_eventLoopSync)
        {
            if (!IsCurrentEventLoopSessionLocked(expectedSessionId, ownership.EventLoopGeneration)
                || ownership.EventLoopGeneration != _eventConnectionGeneration
                || ownership.ConnectionEpoch <= 0
                || ownership.ConnectionEpoch != _eventConnectionEpoch
                || _eventConnectionRetired)
            {
                throw new OperationCanceledException("The OpenCode acquisition belongs to a retired connection/application generation.");
            }
        }
    }

    private bool IsCurrentEventConnectionOwnership(
        string expectedSessionId,
        RuntimeEventConnectionOwnership ownership)
    {
        lock (_eventLoopSync)
        {
            return IsCurrentEventLoopSessionLocked(expectedSessionId, ownership.EventLoopGeneration)
                && ownership.EventLoopGeneration == _eventConnectionGeneration
                && ownership.ConnectionEpoch > 0
                && ownership.ConnectionEpoch == _eventConnectionEpoch
                && !_eventConnectionRetired;
        }
    }

    private bool IsCurrentRetiredEventConnectionNotification(
        string expectedSessionId,
        RuntimeEventConnectionOwnership ownership)
    {
        lock (_eventLoopSync)
        {
            return IsCurrentEventLoopSessionLocked(expectedSessionId, ownership.EventLoopGeneration)
                && ownership.EventLoopGeneration == _eventConnectionGeneration
                && ownership.ConnectionEpoch > 0
                && ownership.ConnectionEpoch == _eventConnectionEpoch
                && _eventConnectionRetired;
        }
    }

    private ITimer? RetireConnectionOwnedWorkUnderStateLock(
        RuntimeEventConnectionOwnership ownership)
    {
        _ = CancelScheduledStreamingDeltaFlush();
        _pendingStreamingDeltaCharacters = 0;
        _pendingStreamingDeltaChangeKind = OpenCodeSessionChangeKind.None;
        _pendingStreamingDeltaTerminalBoundaryCapture = false;
        _pendingStreamingDeltaSessionId = null;
        _pendingStreamingDeltaConnectionOwnership = null;
        _lastStreamingDeltaNotificationUtc = DateTimeOffset.MinValue;
        var pendingActivityTimer = InvalidatePendingChildTaskActivity();
        RetireChildTaskAcquisitionsForConnection(ownership);
        _ = RemoveVerifiedCompletedTaskReceipts(
            (_, receipt) => receipt.ConnectionOwnership == ownership);
        RebuildCombinedState();
        RetireQueuedRefreshForConnection(ownership);
        return pendingActivityTimer;
    }

    private void RetireQueuedRefreshForConnection(RuntimeEventConnectionOwnership ownership)
    {
        lock (_refreshSync)
        {
            if (_queuedRefreshConnectionOwnership != ownership)
            {
                return;
            }

            _queuedRefreshKind = OpenCodeSessionChangeKind.None;
            _queuedRefreshPlan = RuntimeRefreshPlan.None;
            _queuedRefreshEventSessionId = null;
            _queuedRefreshConnectionOwnership = null;
            _queuedRefreshConnectionCancellationToken = default;
            _refreshQueued = 0;
            _diagnosticRefreshQueueSequence = 0;
            _diagnosticRefreshQueuedAtUtc = null;
            _diagnosticQueuedRefreshSource = "unknown";
            _diagnosticQueuedRefreshCoalescedCount = 0;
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

    private bool IsCurrentSessionEvent(string type, JsonElement properties)
    {
        if (!HasActiveSession)
        {
            return false;
        }

        var sessionId = GetPreferredEventSessionId(properties);
        var nestedSessionId = type switch
        {
            "message.updated" when properties.TryGetProperty("info", out var info)
                && info.ValueKind == JsonValueKind.Object => GetOptionalString(info, "sessionID"),
            "message.part.updated" when properties.TryGetProperty("part", out var part)
                && part.ValueKind == JsonValueKind.Object => GetOptionalString(part, "sessionID"),
            _ => null,
        };
        if ((type is "message.updated" or "message.part.updated")
            && (string.IsNullOrWhiteSpace(sessionId) || string.IsNullOrWhiteSpace(nestedSessionId)))
        {
            throw new InvalidDataException("OpenCode selected event is missing complete outer and nested session ownership.");
        }
        if (!string.IsNullOrWhiteSpace(sessionId)
            && !string.IsNullOrWhiteSpace(nestedSessionId)
            && !string.Equals(sessionId, nestedSessionId, StringComparison.Ordinal))
        {
            throw new InvalidDataException("OpenCode selected event contains contradictory session ownership.");
        }

        sessionId ??= nestedSessionId;
        return string.Equals(sessionId, SessionId, StringComparison.Ordinal);
    }

    private bool IsCurrentSessionParentChildLifecycleEvent(string type, JsonElement properties, bool? managedGlobalDirectoryMatched)
    {
        if (type is not "session.created" and not "session.updated" and not "session.deleted"
            || !HasActiveSession
            || managedGlobalDirectoryMatched != true)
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
            || managedGlobalDirectoryMatched != true)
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
            || managedGlobalDirectoryMatched != true)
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
        return type is "permission.asked" or "permission.replied";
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

    private async Task<OpenCodeSessionChangeKind> CloseRunAdmissionAsync(
        string promptMessageId,
        CancellationToken cancellationToken)
    {
        var commit = await MutatePublicStateAsync(
            () =>
            {
                CloseRunAdmission(promptMessageId);
                return true;
            },
            cancellationToken).ConfigureAwait(false);
        return commit.ChangeKind;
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
        var terminalFinish = GetOptionalString(info, "finish") is { Length: > 0 }
            || ParseMessageFailure(info) is not null;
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

    private bool IsCancelledRunAbortError(JsonElement properties)
    {
        return !string.IsNullOrWhiteSpace(_cancelledPromptMessageId)
               && properties.TryGetProperty("error", out var error)
               && error.ValueKind == JsonValueKind.Object
               && string.Equals(GetOptionalString(error, "name"), "MessageAbortedError", StringComparison.Ordinal);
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

        foreach (var propertyName in new[] { "status", "data" })
        {
            if (properties.TryGetProperty(propertyName, out var nested)
                && TryExtractPromptErrorText(nested, out var nestedText))
            {
                return nestedText;
            }
        }

        return "The provider request failed.";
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
                foreach (var propertyName in new[] { "message", "data", "detail", "error", "reason", "cause" })
                {
                    if (TryExtractPromptErrorText(element, propertyName) is { } nested
                        && !string.IsNullOrWhiteSpace(nested))
                    {
                        text = nested;
                        return true;
                    }
                }

                return false;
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

    private async Task<TranscriptMutationPublication> ApplyUpstreamStatusAsync(
        UpstreamSessionStatus status,
        CancellationToken cancellationToken,
        string? expectedEventSessionId = null,
        RuntimeEventConnectionOwnership? connectionOwnership = null)
    {
        var commit = await MutatePublicStateAsync(
            () =>
            {
            if (expectedEventSessionId is not null && connectionOwnership is { } ownership)
            {
                EnsureCurrentEventConnectionOwnership(expectedEventSessionId, ownership);
            }
            ApplyStatus(
                status,
                out var terminalPromptMessageToPersist,
                out var captureTerminalBoundary,
                expectedEventSessionId,
                connectionOwnership);
            var pendingPublication = DrainPendingStreamingDeltaPublication(expectedEventSessionId, connectionOwnership);
            var changeKind = pendingPublication.ChangeKind;
            captureTerminalBoundary |= pendingPublication.CaptureTerminalBoundary;
            return (changeKind, terminalPromptMessageToPersist, captureTerminalBoundary);
            },
            cancellationToken).ConfigureAwait(false);

        return new TranscriptMutationPublication(
            commit.ChangeKind | commit.Result.changeKind,
            commit.Result.terminalPromptMessageToPersist is not null || commit.Result.captureTerminalBoundary);
    }

    private async Task<(OpenCodeSessionChangeKind ChangeKind, bool CaptureTerminalBoundary)> ReapplyCurrentUpstreamStatusAsync(
        CancellationToken cancellationToken,
        string? expectedEventSessionId = null,
        RuntimeEventConnectionOwnership? connectionOwnership = null,
        RuntimeEventWriteAdmission? responseWriteAdmission = null)
    {
        var commit = await MutatePublicStateAsync(
            () =>
            {
            EnsureEventWriteResponseOwnership(responseWriteAdmission);
            if (expectedEventSessionId is not null && connectionOwnership is { } ownership)
            {
                EnsureCurrentEventConnectionOwnership(expectedEventSessionId, ownership);
            }
            ApplyStatus(
                GetCurrentUpstreamStatus(),
                out var terminalPromptMessageToPersist,
                out var captureTerminalBoundary,
                expectedEventSessionId,
                connectionOwnership);
            var pendingPublication = DrainPendingStreamingDeltaPublication(expectedEventSessionId, connectionOwnership);
            var changeKind = pendingPublication.ChangeKind;
            captureTerminalBoundary |= pendingPublication.CaptureTerminalBoundary;
            return (changeKind, terminalPromptMessageToPersist, captureTerminalBoundary);
            },
            cancellationToken).ConfigureAwait(false);

        return (
            commit.ChangeKind | commit.Result.changeKind,
            commit.Result.terminalPromptMessageToPersist is not null || commit.Result.captureTerminalBoundary);
    }

    private UpstreamSessionStatus GetCurrentUpstreamStatus()
    {
        return _retryAttempt.HasValue
            ? new UpstreamSessionStatus("retry", _retryAttempt, _retryMessage)
            : _upstreamBusy
                ? new UpstreamSessionStatus("busy")
                : IdleStatus;
    }

    private async Task<OpenCodeSessionChangeKind> TryApplySafeChildTaskActivityAsync(
        string type,
        JsonElement properties,
        bool allowPendingObservation,
        string eventLoopSessionId,
        long eventLoopGeneration,
        long childTaskActivityGeneration,
        RuntimeEventConnectionOwnership connectionOwnership,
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
            return OpenCodeSessionChangeKind.None;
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
            return OpenCodeSessionChangeKind.None;
        }

        var commit = await MutatePublicStateAsync(
            () =>
            {
            EnsureCurrentEventConnectionOwnership(eventLoopSessionId, connectionOwnership);
            if (childTaskActivityGeneration != Interlocked.Read(ref _childTaskActivityGeneration)
                || !IsCurrentEventLoopSession(eventLoopSessionId, eventLoopGeneration))
            {
                RecordDecision("rejected:stale-generation");
                return OpenCodeSessionChangeKind.None;
            }

            var safeMatches = GetSafeActiveChildTasksInOrder(includeResumedActivity: true)
                .Where(task => string.Equals(task.ChildSession.SessionId, childSessionKey, StringComparison.Ordinal))
                .ToArray();
            if (safeMatches.Length == 0 && allowPendingObservation)
            {
                var knownLifecycleCount = CountChildTaskLifecyclesForSession(childSessionKey);
                if (!string.IsNullOrWhiteSpace(_revertMessageId)
                    || GetDefinitivelyDisqualifiedChildSessionIds().Contains(childSessionKey))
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
                        messageOwnership,
                        eventLoopSessionId,
                        connectionOwnership);
                    RecordDecision($"buffered:awaiting-exact-binding:known{knownLifecycleCount}");
                }

                return OpenCodeSessionChangeKind.None;
            }

            if (safeMatches.Length != 1 || !safeMatches[0].CanPublishInvocationActivity)
            {
                RemovePendingChildTaskActivity(childSessionKey);
                var cleared = ClearChildTaskActivityStateForChild(childSessionKey);
                RecordDecision(cleared
                    ? "cleared:ambiguous-or-unauthorized-binding"
                    : "rejected:ambiguous-or-unauthorized-binding");
                return OpenCodeSessionChangeKind.None;
            }

            if (safeMatches[0].Status != OpenCodeToolStatus.Running)
            {
                RetainPendingChildTaskActivity(
                    childSessionKey,
                    observation,
                    childStatus is not null,
                    summary,
                    messageOwnership,
                    eventLoopSessionId,
                    connectionOwnership);
                RecordDecision("buffered:awaiting-running-binding");
                return OpenCodeSessionChangeKind.None;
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
                return OpenCodeSessionChangeKind.None;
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
                return OpenCodeSessionChangeKind.None;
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
                    return OpenCodeSessionChangeKind.None;
                }

                RecordDecision(subscription.Failed
                    ? "rejected:state-init-failed"
                    : "buffered:state-init-in-flight");
                _ = subscriptionChanged && RebuildChildTaskActivitySummaries();
                return OpenCodeSessionChangeKind.None;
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
                    return OpenCodeSessionChangeKind.None;
                }

                var changed = SetRetainedChildTaskActivitySummary(taskKey, activitySummary);
                RecordDecision(changed ? "applied:tool-observation" : "observed:tool-no-change");
                return OpenCodeSessionChangeKind.None;
            }

            if (hasActivityFact)
            {
                RecordDecision(subscription.RequiresExactTurnBoundary
                    ? bufferedUnownedObservation
                        ? "buffered:awaiting-message-ownership"
                        : "rejected:tool-outside-exact-turn"
                    : "rejected:tool-outside-exact-turn");
                return OpenCodeSessionChangeKind.None;
            }

            if (hasMessageOwnership)
            {
                RecordDecision(subscription.InitializationStarted
                    ? "observed:message-ownership"
                    : "buffered:awaiting-turn-boundary");
                return OpenCodeSessionChangeKind.None;
            }

            if (subscription.RequiresExactTurnBoundary && childStatus is not null)
            {
                var cleared = SetRetryChildTaskActivitySummary(taskKey, null);
                RecordDecision("rejected:retry-outside-exact-turn");
                return OpenCodeSessionChangeKind.None;
            }

            var retryChanged = SetRetryChildTaskActivitySummary(taskKey, summary);
            RecordDecision(retryChanged
                ? summary is null ? "applied:retry-cleared" : "applied:retry"
                : summary is null ? "observed:retry-clear-no-change" : "observed:retry-no-change");
            return OpenCodeSessionChangeKind.None;
            },
            cancellationToken).ConfigureAwait(false);
        return commit.ChangeKind | commit.Result;
    }

    private static OpenCodeTaskActivitySummary? TryCreateChildRetryActivitySummary(UpstreamSessionStatus status)
    {
        var normalizedTitle = OpenCodeTextNormalization.NormalizeSingleLine(
            status.RetryMessage,
            treatControlsAsWhitespace: true);
        return string.Equals(status.Type, "retry", StringComparison.OrdinalIgnoreCase) && status.RetryAttempt is > 0
            ? new OpenCodeTaskActivitySummary("retry", OpenCodeToolStatus.Running, normalizedTitle, DateTimeOffset.UtcNow)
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

        var normalizedName = OpenCodeTextNormalization.NormalizeSingleLine(
            GetOptionalString(part, "tool"),
            OpenCodeToolPresentationFacts.MaxStringTextElements,
            treatControlsAsWhitespace: true);
        var normalizedTitle = OpenCodeTextNormalization.NormalizeSingleLine(
            GetOptionalString(state, "title"),
            treatControlsAsWhitespace: true);
        if (string.IsNullOrWhiteSpace(normalizedName)
            || string.IsNullOrWhiteSpace(normalizedTitle))
        {
            return false;
        }

        if (!TryParseCurrentOrCompletedToolActivityStatus(GetOptionalString(state, "status"), out var status))
        {
            return false;
        }

        summary = new OpenCodeTaskActivitySummary(
            normalizedName,
            status,
            normalizedTitle,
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

        var normalizedName = OpenCodeTextNormalization.NormalizeSingleLine(
            summary.ToolName,
            OpenCodeToolPresentationFacts.MaxStringTextElements,
            treatControlsAsWhitespace: true);
        if (string.IsNullOrWhiteSpace(normalizedName))
        {
            return null;
        }

        return summary with
        {
            ToolName = normalizedName,
            Title = OpenCodeTextNormalization.NormalizeSingleLine(
                summary.Title,
                treatControlsAsWhitespace: true),
        };
    }

    private void RetainPendingChildTaskActivity(
        string childSessionId,
        ChildTaskActivityObservation? observation,
        bool replaceRetrySummary,
        OpenCodeTaskActivitySummary? retrySummary,
        ChildTaskMessageOwnership? messageOwnership,
        string expectedEventSessionId,
        RuntimeEventConnectionOwnership connectionOwnership)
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

        if (_pendingChildTaskActivity.TryGetValue(childSessionId, out var pending)
            && (!string.Equals(pending.ExpectedEventSessionId, expectedEventSessionId, StringComparison.Ordinal)
                || pending.ConnectionOwnership != connectionOwnership))
        {
            _pendingChildTaskActivity.Remove(childSessionId);
            pending = null;
        }

        if (pending is null)
        {
            if (observation is null && (!replaceRetrySummary || retrySummary is null) && messageOwnership is null
                || _pendingChildTaskActivity.Count >= PendingChildTaskActivityMaxChildren)
            {
                return;
            }

            pending = new PendingChildTaskActivityState(expectedEventSessionId, connectionOwnership);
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
                    _pendingChildTaskActivityTimerGeneration,
                    _pendingChildTaskActivity.Values.First().ExpectedEventSessionId,
                    _pendingChildTaskActivity.Values.First().ConnectionOwnership);
                _pendingChildTaskActivityTimer = _timeProvider.CreateTimer(
                    static state =>
                    {
                        var timerRegistration = (PendingChildTaskActivityTimerRegistration)state!;
                        timerRegistration.Owner.OnPendingChildTaskActivityExpiry(timerRegistration);
                    },
                    registration,
                    Timeout.InfiniteTimeSpan,
                    Timeout.InfiniteTimeSpan);
            }

            _pendingChildTaskActivityTimer.Change(dueTime, Timeout.InfiniteTimeSpan);
        }
    }

    private void OnPendingChildTaskActivityExpiry(PendingChildTaskActivityTimerRegistration registration)
    {
        lock (_pendingChildTaskActivityTimerSync)
        {
            if (_disposed || registration.Generation != _pendingChildTaskActivityTimerGeneration)
            {
                return;
            }

            _pendingChildTaskActivityTimerCallbacks++;
            _pendingChildTaskActivityTimerDrained ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        _ = ExpirePendingChildTaskActivityAsync(registration);
    }

    private async Task ExpirePendingChildTaskActivityAsync(PendingChildTaskActivityTimerRegistration registration)
    {
        try
        {
            await _eventApplicationLock.WaitAsync(_disposeCts.Token).ConfigureAwait(false);
            try
            {
                EnsureCurrentEventConnectionOwnership(registration.ExpectedEventSessionId, registration.ConnectionOwnership);
                await _stateLock.WaitAsync(_disposeCts.Token).ConfigureAwait(false);
                try
                {
                    EnsureCurrentEventConnectionOwnership(registration.ExpectedEventSessionId, registration.ConnectionOwnership);
                    lock (_pendingChildTaskActivityTimerSync)
                    {
                        if (_disposed || registration.Generation != _pendingChildTaskActivityTimerGeneration)
                        {
                            return;
                        }
                    }

                    var now = _timeProvider.GetTimestamp();
                    foreach (var childSessionId in _pendingChildTaskActivity
                                 .Where(pair => pair.Value.ConnectionOwnership == registration.ConnectionOwnership
                                     && string.Equals(pair.Value.ExpectedEventSessionId, registration.ExpectedEventSessionId, StringComparison.Ordinal)
                                     && _timeProvider.GetElapsedTime(pair.Value.ObservedAtTimestamp, now) >= PendingChildTaskActivityLifetime)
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
            finally
            {
                _eventApplicationLock.Release();
            }
        }
        catch (OperationCanceledException) when (
            _disposeCts.IsCancellationRequested
            || !IsCurrentEventConnectionOwnership(registration.ExpectedEventSessionId, registration.ConnectionOwnership))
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

    private void PruneChildTaskActivitySummariesToSafeActiveTasks()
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
        _ = changed && RebuildChildTaskActivitySummaries();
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
        return RebuildChildTaskActivitySummaries(SnapshotVerifiedCompletedTaskReceipts());
    }

    private bool RebuildChildTaskActivitySummaries(
        IReadOnlyList<VerifiedCompletedTaskReceipt> verifiedReceipts)
    {
        var next = new Dictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary>(_retainedChildTaskActivitySummaries);
        foreach (var key in next.Keys
                     .Where(key => !IsInteractionVisible(key.SourceMessageId, key.ToolCallId))
                     .ToArray())
        {
            next.Remove(key);
        }

        foreach (var pair in _retryChildTaskActivitySummaries
                     .Where(pair => IsInteractionVisible(pair.Key.SourceMessageId, pair.Key.ToolCallId)))
        {
            next[pair.Key] = pair.Value;
        }

        foreach (var receipt in verifiedReceipts)
        {
            if (receipt.Summary is not null
                && IsInteractionVisible(receipt.TaskKey.SourceMessageId, receipt.TaskKey.ToolCallId))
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

    private async Task<(
        bool Complete,
        OpenCodeSessionChangeKind ChangeKind,
        bool CaptureTerminalBoundary)> TryApplyMessageUpdatedAsync(
        JsonElement properties,
        string expectedEventSessionId,
        RuntimeEventConnectionOwnership connectionOwnership,
        CancellationToken cancellationToken)
    {
        if (!properties.TryGetProperty("info", out var info) || info.ValueKind != JsonValueKind.Object)
        {
            return (false, OpenCodeSessionChangeKind.None, false);
        }

        var messageId = GetOptionalString(info, "id");
        if (string.IsNullOrWhiteSpace(messageId))
        {
            return (false, OpenCodeSessionChangeKind.None, false);
        }

        var routedPendingChangeKind = OpenCodeSessionChangeKind.None;
        var captureTerminalBoundary = false;
        var before = default(RuntimePublicSessionProjection);
        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            EnsureCurrentEventConnectionOwnership(expectedEventSessionId, connectionOwnership);
            EnsureInitialized();
            before = BeginPublicStateCommitUnderLock();
            ObserveRunMessage(properties);
            if (_retiredSubmittedPromptSourceMessageIds.Contains(messageId))
            {
                return (true, OpenCodeSessionChangeKind.None, false);
            }

            if (IsSelectedRegionOwnerMessageId(messageId)
                && ApplySelectedRegionLifecycleTransition(
                    new TranscriptLifecycleTransition(TranscriptLifecycleTransitionKind.MessageUpdated, messageId, null, info)))
            {
                ClearLiveMessageRemovalTombstone(messageId);
                MarkLiveMessageUpdated(messageId);
                PublishSelectedRegionResidency();
                var mutationPublication = ApplyLiveTranscriptMutation(
                    expectedEventSessionId,
                    connectionOwnership);
                routedPendingChangeKind |= mutationPublication.ChangeKind;
                captureTerminalBoundary |= mutationPublication.CaptureTerminalBoundary;
            }
            else
            {
                var existing = _liveMessages.FirstOrDefault(message => string.Equals(message.Id, messageId, StringComparison.Ordinal));
                var message = ParseMessageInfo(info, existing?.Parts ?? Array.Empty<OpenCodeMessagePart>());
                if (!IsCurrentSeamMessage(message)
                    && (_activeTranscriptAcquisition is not { } acquisition
                        || !ActiveTranscriptAcquisitionContainsMessage(acquisition, message)))
                {
                    return (true, OpenCodeSessionChangeKind.None, false);
                }

                if (_removedLiveMessageRevisions.ContainsKey(messageId)
                    && IsActivePendingSubmittedPrompt(null, out _))
                {
                    _activePendingSubmittedPromptPreexistingMessageIds.Add(messageId);
                }
                var activeSubmittedPromptMessageUpdate = IsActiveSubmittedPromptMessageId(message.Id);
                if (TryBeginActivePendingSubmittedPromptProvisionalAlias(message))
                {
                    MarkLiveMessageUpdated(message.Id);
                    var mutationPublication = ApplyLiveTranscriptMutation(
                        expectedEventSessionId,
                        connectionOwnership);
                    routedPendingChangeKind |= mutationPublication.ChangeKind;
                    captureTerminalBoundary |= mutationPublication.CaptureTerminalBoundary;
                }
                else
                {
                    if (!ApplyTranscriptLifecycleTransition(
                            ref _liveMessages,
                            _livePartIdsByMessageId,
                            new TranscriptLifecycleTransition(TranscriptLifecycleTransitionKind.MessageUpdated, message.Id, null, info)))
                    {
                        return (false, OpenCodeSessionChangeKind.None, false);
                    }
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
                    MarkLiveMessageUpdated(message.Id);
                    PromoteActiveAcquisitionOrphans(message.Id);
                    var mutationPublication = ApplyLiveTranscriptMutation(
                        expectedEventSessionId,
                        connectionOwnership);
                    routedPendingChangeKind |= mutationPublication.ChangeKind;
                    captureTerminalBoundary |= mutationPublication.CaptureTerminalBoundary;
                }
            }
            routedPendingChangeKind |= CompletePublicStateCommitUnderLock(before);
        }
        finally
        {
            _stateLock.Release();
        }

        var changeKind = routedPendingChangeKind;
        return (true, changeKind, captureTerminalBoundary);
    }

    private async Task<(
        bool Complete,
        OpenCodeSessionChangeKind ChangeKind,
        bool CaptureTerminalBoundary)> TryApplyMessageRemovedAsync(
        JsonElement properties,
        string expectedEventSessionId,
        RuntimeEventConnectionOwnership connectionOwnership,
        CancellationToken cancellationToken)
    {
        var messageId = GetOptionalString(properties, "messageID");
        if (string.IsNullOrWhiteSpace(messageId))
        {
            return (false, OpenCodeSessionChangeKind.None, false);
        }

        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        var changed = false;
        var routedPendingChangeKind = OpenCodeSessionChangeKind.None;
        var captureTerminalBoundary = false;
        var before = default(RuntimePublicSessionProjection);
        try
        {
            EnsureCurrentEventConnectionOwnership(expectedEventSessionId, connectionOwnership);
            EnsureInitialized();
            before = BeginPublicStateCommitUnderLock();
            if (_retiredSubmittedPromptSourceMessageIds.Contains(messageId))
            {
                return (true, OpenCodeSessionChangeKind.None, false);
            }

            ClearLiveMessageUpdateState(messageId);
            foreach (var key in _liveTextDeltaAccumulators.Keys.Where(key => string.Equals(key.MessageId, messageId, StringComparison.Ordinal)).ToArray())
            {
                _liveTextDeltaAccumulators.Remove(key);
            }
            _optimisticRollbackMessageIds.Remove(messageId);
            ClearActivePendingSubmittedPromptProvisionalAlias(messageId);
            ClearActiveSubmittedPromptTurn(messageId);
            var messages = _liveMessages.ToList();
            if (messages.RemoveAll(message => string.Equals(message.Id, messageId, StringComparison.Ordinal)) == 0)
            {
                if (ApplySelectedRegionLifecycleTransition(
                        new TranscriptLifecycleTransition(TranscriptLifecycleTransitionKind.MessageRemoved, messageId, null, default)))
                {
                    _selectedRegionExistingReplaySourceIds = _selectedRegionExistingReplaySourceIds
                        .Where(id => !string.Equals(id, messageId, StringComparison.Ordinal))
                        .ToHashSet(StringComparer.Ordinal);
                    PublishSelectedRegionResidency();
                    var mutationPublication = ApplyLiveTranscriptMutation(
                        expectedEventSessionId,
                        connectionOwnership);
                    routedPendingChangeKind |= mutationPublication.ChangeKind;
                    captureTerminalBoundary |= mutationPublication.CaptureTerminalBoundary;
                    MarkLiveMessageRemoved(messageId);
                    changed = true;
                }
                else
                {
                    var mutationPublication = ApplyLiveTranscriptMutation(
                        expectedEventSessionId,
                        connectionOwnership);
                    routedPendingChangeKind |= mutationPublication.ChangeKind;
                    captureTerminalBoundary |= mutationPublication.CaptureTerminalBoundary;
                    MarkLiveMessageRemoved(messageId);
                    changed = true;
                }
            }
            else
            {
                _ = ApplyTranscriptLifecycleTransition(
                    ref _liveMessages,
                    _livePartIdsByMessageId,
                    new TranscriptLifecycleTransition(TranscriptLifecycleTransitionKind.MessageRemoved, messageId, null, default));
                var mutationPublication = ApplyLiveTranscriptMutation(
                    expectedEventSessionId,
                    connectionOwnership);
                routedPendingChangeKind |= mutationPublication.ChangeKind;
                captureTerminalBoundary |= mutationPublication.CaptureTerminalBoundary;
                MarkLiveMessageRemoved(messageId);
                changed = true;
            }
            routedPendingChangeKind |= CompletePublicStateCommitUnderLock(before);
        }
        finally
        {
            _stateLock.Release();
        }

        var changeKind = changed
            ? routedPendingChangeKind
            : OpenCodeSessionChangeKind.None;
        return (true, changeKind, captureTerminalBoundary);
    }

    private async Task<(
        bool Complete,
        OpenCodeSessionChangeKind ChangeKind,
        bool CaptureTerminalBoundary,
        bool QueueTaskMetadataRepair)> TryApplyPartUpdatedAsync(
        JsonElement properties,
        string expectedEventSessionId,
        RuntimeEventConnectionOwnership connectionOwnership,
        CancellationToken cancellationToken)
    {
        if (!properties.TryGetProperty("part", out var partElement) || partElement.ValueKind != JsonValueKind.Object)
        {
            return (false, OpenCodeSessionChangeKind.None, false, false);
        }

        if (!TryParseLivePartIdentity(partElement, out var partId, out var messageId))
        {
            return (false, OpenCodeSessionChangeKind.None, false, false);
        }

        var partType = GetOptionalString(partElement, "type");
        if (IsProtocolOnlyMessagePartType(partType))
        {
            return (true, OpenCodeSessionChangeKind.None, false, false);
        }

        if (string.Equals(partType, "step-finish", StringComparison.Ordinal))
        {
            return await TryApplyStepFinishUpdatedAsync(
                messageId,
                partElement,
                expectedEventSessionId,
                connectionOwnership,
                cancellationToken).ConfigureAwait(false);
        }

        var routedPendingChangeKind = OpenCodeSessionChangeKind.None;
        var captureTerminalBoundary = false;
        var queueTaskMetadataRepair = false;
        var before = default(RuntimePublicSessionProjection);
        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        var activeSubmittedPromptPartApplied = false;
        try
        {
            EnsureCurrentEventConnectionOwnership(expectedEventSessionId, connectionOwnership);
            EnsureInitialized();
            before = BeginPublicStateCommitUnderLock();
            var sourceMessageId = messageId;
            if (_retiredSubmittedPromptSourceMessageIds.Contains(sourceMessageId))
            {
                return (true, OpenCodeSessionChangeKind.None, false, false);
            }

            ClearLivePartUpdateState(messageId, partId);
            _liveTextDeltaAccumulators.Remove((messageId, partId));
            if (TryApplyActiveSubmittedPromptPartUpdate(sourceMessageId, partId, partElement, out var activeSubmittedPromptMessageId))
            {
                ClearLivePartRemovalTombstone(activeSubmittedPromptMessageId!, partId);
                MarkLivePartUpdated(sourceMessageId, partId);
                var mutationPublication = ApplyLiveTranscriptMutation(
                    expectedEventSessionId,
                    connectionOwnership);
                routedPendingChangeKind |= mutationPublication.ChangeKind;
                captureTerminalBoundary |= mutationPublication.CaptureTerminalBoundary;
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
                    if (ApplySelectedRegionLifecycleTransition(
                            new TranscriptLifecycleTransition(TranscriptLifecycleTransitionKind.PartUpdated, messageId, partId, partElement)))
                    {
                        ClearLivePartRemovalTombstone(messageId, partId);
                        MarkLivePartUpdated(messageId, partId);
                        PublishSelectedRegionResidency();
                        var selectedMutationPublication = ApplyLiveTranscriptMutation(
                            expectedEventSessionId,
                            connectionOwnership);
                        routedPendingChangeKind |= selectedMutationPublication.ChangeKind;
                        captureTerminalBoundary |= selectedMutationPublication.CaptureTerminalBoundary;
                        activeSubmittedPromptPartApplied = true;
                        goto PartApplied;
                    }

                    if (_removedLiveMessageRevisions.ContainsKey(messageId))
                    {
                        return (true, OpenCodeSessionChangeKind.None, false, false);
                    }

                    if (TryRetainActiveAcquisitionOrphan(messageId, partId, partElement))
                    {
                        return (true, OpenCodeSessionChangeKind.None, false, false);
                    }

                    return (
                        TryParseMessagePart(
                            partElement,
                            OpenCodeTextFormat.PlainText,
                            messageId,
                            out _),
                        OpenCodeSessionChangeKind.None,
                        false,
                        false);
                }

                var message = _liveMessages[messageIndex];
                if (!partWasParsedForProvisionalAlias
                    && !TryParseMessagePart(partElement, GetDefaultTextFormat(message.Role), messageId, out part))
                {
                    return (false, OpenCodeSessionChangeKind.None, false, false);
                }

                RecordTaskMetadataTransitionFromPartElement(
                    "sse.message.part.updated",
                    "part-updated",
                    messageId,
                    partId,
                    partElement);
                queueTaskMetadataRepair = ShouldQueueMissingTaskMetadataRepair(part);

                if (partWasParsedForProvisionalAlias)
                {
                    var parts = message.Parts.ToList();
                    var partIds = _livePartIdsByMessageId.TryGetValue(message.Id, out var retainedPartIds)
                        ? retainedPartIds.ToList()
                        : Enumerable.Range(0, parts.Count).Select(index => index.ToString(CultureInfo.InvariantCulture)).ToList();
                    var partIndex = provisionalAliasPartIndex;
                    if (partIndex < 0 || partIndex >= parts.Count)
                    {
                        return (false, OpenCodeSessionChangeKind.None, false, false);
                    }

                    parts[partIndex] = part;
                    partIds[partIndex] = partId;
                    var updatedMessage = message with { Parts = new ReadOnlyCollection<OpenCodeMessagePart>(parts) };
                    ReplaceLiveMessagePartList(messageIndex, updatedMessage, partIds);
                }
                else if (!ApplyTranscriptLifecycleTransition(
                             ref _liveMessages,
                             _livePartIdsByMessageId,
                             new TranscriptLifecycleTransition(
                                 TranscriptLifecycleTransitionKind.PartUpdated,
                                 messageId,
                                 partId,
                                 partElement)))
                {
                    return (false, OpenCodeSessionChangeKind.None, false, false);
                }

                ClearLivePartRemovalTombstone(message.Id, partId);
                MarkLivePartUpdated(sourceMessageId, partId);
                TryCoalesceEquivalentActivePendingSubmittedPrompt(message.Id);
                TryCompleteActivePendingSubmittedPromptProvisionalAlias(sourceMessageId);
                var mutationPublication = ApplyLiveTranscriptMutation(
                    expectedEventSessionId,
                    connectionOwnership);
                routedPendingChangeKind |= mutationPublication.ChangeKind;
                captureTerminalBoundary |= mutationPublication.CaptureTerminalBoundary;
            }

            PartApplied:
            routedPendingChangeKind |= CompletePublicStateCommitUnderLock(before);
        }
        finally
        {
            _stateLock.Release();
        }

        var changeKind = routedPendingChangeKind;
        return (true, changeKind, captureTerminalBoundary, queueTaskMetadataRepair);
    }

    private static bool IsProtocolOnlyMessagePartType(string? partType)
    {
        return partType is "agent" or "patch" or "snapshot" or "step-start";
    }

    private async Task<(
        bool Complete,
        OpenCodeSessionChangeKind ChangeKind,
        bool CaptureTerminalBoundary,
        bool QueueTaskMetadataRepair)> TryApplyStepFinishUpdatedAsync(
        string messageId,
        JsonElement partElement,
        string expectedEventSessionId,
        RuntimeEventConnectionOwnership connectionOwnership,
        CancellationToken cancellationToken)
    {
        var routedPendingChangeKind = OpenCodeSessionChangeKind.None;
        var captureTerminalBoundary = false;
        var before = default(RuntimePublicSessionProjection);
        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            EnsureCurrentEventConnectionOwnership(expectedEventSessionId, connectionOwnership);
            EnsureInitialized();
            before = BeginPublicStateCommitUnderLock();
            var messageIndex = FindLiveMessageIndex(messageId);
            if (messageIndex < 0)
            {
                return (false, OpenCodeSessionChangeKind.None, false, false);
            }

            var message = _liveMessages[messageIndex];
            var incoming = new List<OpenCodeDiagnosticItem>();
            AddDiagnostics(partElement, incoming);
            var diagnostics = message.Diagnostics.ToList();
            foreach (var item in incoming)
            {
                if (!diagnostics.Contains(item))
                {
                    diagnostics.Add(item);
                }
            }

            var updatedMessage = message with
            {
                Diagnostics = new ReadOnlyCollection<OpenCodeDiagnosticItem>(diagnostics),
            };
            var candidateMessages = _liveMessages.ToArray();
            candidateMessages[messageIndex] = updatedMessage;

            ReplaceLiveMessagePartList(messageIndex, updatedMessage, GetLivePartIds(message.Id, message.Parts.Count));
            MarkLiveMessageUpdated(messageId);
            var mutationPublication = ApplyLiveTranscriptMutation(
                expectedEventSessionId,
                connectionOwnership);
            routedPendingChangeKind |= mutationPublication.ChangeKind;
            captureTerminalBoundary |= mutationPublication.CaptureTerminalBoundary;
            routedPendingChangeKind |= CompletePublicStateCommitUnderLock(before);
        }
        finally
        {
            _stateLock.Release();
        }

        return (
            true,
            routedPendingChangeKind,
            captureTerminalBoundary,
            false);
    }

    private async Task<(
        bool Complete,
        OpenCodeSessionChangeKind ChangeKind,
        bool CaptureTerminalBoundary)> TryApplyPartRemovedAsync(
        JsonElement properties,
        string expectedEventSessionId,
        RuntimeEventConnectionOwnership connectionOwnership,
        CancellationToken cancellationToken)
    {
        var messageId = GetOptionalString(properties, "messageID");
        var partId = GetOptionalString(properties, "partID");
        if (string.IsNullOrWhiteSpace(messageId) || string.IsNullOrWhiteSpace(partId))
        {
            return (false, OpenCodeSessionChangeKind.None, false);
        }

        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        var changed = false;
        var routedPendingChangeKind = OpenCodeSessionChangeKind.None;
        var captureTerminalBoundary = false;
        var before = default(RuntimePublicSessionProjection);
        try
        {
            EnsureCurrentEventConnectionOwnership(expectedEventSessionId, connectionOwnership);
            EnsureInitialized();
            before = BeginPublicStateCommitUnderLock();
            if (_retiredSubmittedPromptSourceMessageIds.Contains(messageId))
            {
                return (true, OpenCodeSessionChangeKind.None, false);
            }
            ClearLivePartUpdateState(messageId, partId);
            ClearActivePendingSubmittedPromptProvisionalAlias(messageId);
            ClearActiveSubmittedPromptPartAlias(messageId, partId);
            var messageIndex = FindLiveMessageIndex(messageId);
            if (messageIndex < 0)
            {
                if (ApplySelectedRegionLifecycleTransition(
                        new TranscriptLifecycleTransition(TranscriptLifecycleTransitionKind.PartRemoved, messageId, partId, default)))
                {
                    PublishSelectedRegionResidency();
                    var mutationPublication = ApplyLiveTranscriptMutation(
                        expectedEventSessionId,
                        connectionOwnership);
                    routedPendingChangeKind |= mutationPublication.ChangeKind;
                    captureTerminalBoundary |= mutationPublication.CaptureTerminalBoundary;
                    MarkLivePartRemoved(messageId, partId);
                    changed = true;
                }
                else
                {
                    var mutationPublication = ApplyLiveTranscriptMutation(
                        expectedEventSessionId,
                        connectionOwnership);
                    routedPendingChangeKind |= mutationPublication.ChangeKind;
                    captureTerminalBoundary |= mutationPublication.CaptureTerminalBoundary;
                    MarkLivePartRemoved(messageId, partId);
                    changed = true;
                }
            }
            else
            {
                var message = _liveMessages[messageIndex];
                var parts = message.Parts.ToList();
                var partIds = GetLivePartIds(message.Id, parts.Count);
                var partIndex = partIds.FindIndex(id => string.Equals(id, partId, StringComparison.Ordinal));
                if (partIndex < 0 || partIndex >= parts.Count)
                {
                    var mutationPublication = ApplyLiveTranscriptMutation(
                        expectedEventSessionId,
                        connectionOwnership);
                    routedPendingChangeKind |= mutationPublication.ChangeKind;
                    captureTerminalBoundary |= mutationPublication.CaptureTerminalBoundary;
                    MarkLivePartRemoved(messageId, partId);
                    changed = true;
                }
                else
                {
                    _ = ApplyTranscriptLifecycleTransition(
                        ref _liveMessages,
                        _livePartIdsByMessageId,
                        new TranscriptLifecycleTransition(TranscriptLifecycleTransitionKind.PartRemoved, messageId, partId, default));
                    var mutationPublication = ApplyLiveTranscriptMutation(
                        expectedEventSessionId,
                        connectionOwnership);
                    routedPendingChangeKind |= mutationPublication.ChangeKind;
                    captureTerminalBoundary |= mutationPublication.CaptureTerminalBoundary;
                    MarkLivePartRemoved(messageId, partId);
                    changed = true;
                }
            }
            routedPendingChangeKind |= CompletePublicStateCommitUnderLock(before);
        }
        finally
        {
            _stateLock.Release();
        }

        var changeKind = changed
            ? routedPendingChangeKind
            : OpenCodeSessionChangeKind.None;
        return (true, changeKind, captureTerminalBoundary);
    }

    private async Task<(
        bool Complete,
        OpenCodeSessionChangeKind ChangeKind,
        bool PublishImmediately,
        bool CapturePendingTerminalBoundary)> TryApplyPartDeltaAsync(
        JsonElement properties,
        long eventReceivedTimestamp,
        string expectedEventSessionId,
        RuntimeEventConnectionOwnership connectionOwnership,
        CancellationToken cancellationToken)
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
            return (false, OpenCodeSessionChangeKind.None, true, false);
        }

        var validMessageId = messageId!;
        var validPartId = partId!;
        var validDelta = delta!;

        var shouldNotify = false;
        var applied = false;
        var retainedOrphanDelta = false;
        var ignoredInapplicableDelta = false;
        var receiptChangeKind = OpenCodeSessionChangeKind.None;
        var before = default(RuntimePublicSessionProjection);
        var pendingChangeKind = OpenCodeSessionChangeKind.None;
        var capturePendingTerminalBoundary = false;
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
            EnsureCurrentEventConnectionOwnership(expectedEventSessionId, connectionOwnership);
            EnsureInitialized();
            before = BeginPublicStateCommitUnderLock();
            if (_retiredSubmittedPromptSourceMessageIds.Contains(validMessageId))
            {
                return (true, OpenCodeSessionChangeKind.None, true, false);
            }

            pendingCharactersBefore = _pendingStreamingDeltaCharacters;
                var messageIndex = FindLiveMessageIndex(validMessageId);
                if (messageIndex < 0 || !_livePartIdsByMessageId.TryGetValue(validMessageId, out var partIds))
                {
                    var selectedBaseText = GetSelectedRegionResidentPartText(validMessageId, validPartId);
                    if (ApplySelectedRegionLifecycleTransition(
                            new TranscriptLifecycleTransition(
                                TranscriptLifecycleTransitionKind.TextDelta,
                                validMessageId,
                                validPartId,
                                default,
                                validDelta)))
                    {
                        if (selectedBaseText is not null)
                        {
                            _liveTextDeltaAccumulators[(validMessageId, validPartId)] = new LiveTextDeltaAccumulator(
                                selectedBaseText,
                                selectedBaseText + validDelta);
                        }
                        MarkLivePartUpdated(validMessageId, validPartId);
                        PublishSelectedRegionResidency();
                        _liveTranscriptRevision++;
                        receiptChangeKind = CompletePublicStateCommitUnderLock(before);
                        _pendingStreamingDeltaCharacters += validDelta.Length;
                        pendingCharactersAfter = _pendingStreamingDeltaCharacters;
                        shouldNotify = true;
                        applied = true;
                    }
                    else
                    {
                        retainedOrphanDelta = TryAppendActiveAcquisitionOrphanDelta(
                            validMessageId,
                            validPartId,
                            validDelta);
                        rejectReason = retainedOrphanDelta ? null : "message-not-found";
                        ignoredInapplicableDelta = !retainedOrphanDelta;
                    }
                }
                else
                {
                    var partIndex = partIds.FindIndex(id => string.Equals(id, validPartId, StringComparison.Ordinal));
                    var message = _liveMessages[messageIndex];
                    if (partIndex < 0 || partIndex >= message.Parts.Count)
                    {
                        rejectReason = "part-not-found";
                        ignoredInapplicableDelta = true;
                    }
                    else
                    {
                        var baseText = message.Parts[partIndex] switch
                        {
                            OpenCodeTextMessagePart text => text.Text,
                            OpenCodeReasoningMessagePart reasoning => reasoning.Text,
                            _ => null,
                        };
                        if (baseText is null)
                        {
                            rejectReason = "unsupported-part-kind";
                        }
                        else if (!ApplyTranscriptLifecycleTransition(
                                     ref _liveMessages,
                                     _livePartIdsByMessageId,
                                     new TranscriptLifecycleTransition(
                                         TranscriptLifecycleTransitionKind.TextDelta,
                                         validMessageId,
                                         validPartId,
                                         default,
                                         validDelta)))
                        {
                            rejectReason = "part-not-found";
                        }
                        else
                        {
                            var accumulatedText = GetResidentPartText(
                                _liveMessages,
                                _livePartIdsByMessageId,
                                validMessageId,
                                validPartId)!;
                            var accumulatorKey = (validMessageId, validPartId);
                            _liveTextDeltaAccumulators[accumulatorKey] = _liveTextDeltaAccumulators.TryGetValue(accumulatorKey, out var accumulator)
                                ? accumulator with { Value = accumulatedText }
                                : new LiveTextDeltaAccumulator(baseText, accumulatedText);
                            MarkLivePartUpdated(message.Id, validPartId);
                            _liveTranscriptRevision++;
                            PublishLiveTranscriptBaseline();
                            RebuildCombinedState();
                            TryApplySubmittedPromptAssistantActivityState();
                            receiptChangeKind = CompletePublicStateCommitUnderLock(before);
                            _pendingStreamingDeltaCharacters += validDelta.Length;
                            var now = DateTimeOffset.UtcNow;
                            millisecondsSincePreviousNotification = _lastStreamingDeltaNotificationUtc == DateTimeOffset.MinValue
                                ? null
                                : (now - _lastStreamingDeltaNotificationUtc).TotalMilliseconds;
                            shouldNotify = _pendingStreamingDeltaCharacters >= StreamingDeltaNotifyCharacterThreshold
                                || now - _lastStreamingDeltaNotificationUtc >= StreamingDeltaNotifyInterval
                                || (receiptChangeKind & ~OpenCodeSessionChangeKind.Transcript) != OpenCodeSessionChangeKind.None;
                            if (shouldNotify)
                            {
                                _pendingStreamingDeltaCharacters = 0;
                                _lastStreamingDeltaNotificationUtc = now;
                            }

                            pendingCharactersAfter = _pendingStreamingDeltaCharacters;
                            applied = true;
                        }
                    }
                }
            if (!applied)
            {
                pendingCharactersAfter = _pendingStreamingDeltaCharacters;
            }
            else if (shouldNotify)
            {
                var pendingPublication = DrainPendingStreamingDeltaPublication(
                    expectedEventSessionId,
                    connectionOwnership);
                pendingChangeKind = pendingPublication.ChangeKind;
                capturePendingTerminalBoundary = pendingPublication.CaptureTerminalBoundary;
                _lastStreamingDeltaNotificationUtc = DateTimeOffset.UtcNow;
                pendingCharactersAfter = 0;
            }
            else
            {
                _pendingStreamingDeltaSessionId = expectedEventSessionId;
                _pendingStreamingDeltaConnectionOwnership = connectionOwnership;
                _pendingStreamingDeltaChangeKind |= receiptChangeKind;
            }
        }
        finally
        {
            stateLockDurationMs = Stopwatch.GetElapsedTime(stateLockStarted, Stopwatch.GetTimestamp()).TotalMilliseconds;
            _stateLock.Release();
        }

        var applyCompletedTimestamp = Stopwatch.GetTimestamp();
        var receiveToApplyAfterLockMs = Stopwatch.GetElapsedTime(eventReceivedTimestamp, applyCompletedTimestamp).TotalMilliseconds;

        if (retainedOrphanDelta)
        {
            RecordStreamingDeltaDiagnosticEvent(
                "retained-load-orphan",
                messageId,
                partId,
                deltaLength,
                applied: true,
                rejectReason: null,
                pendingCharactersBefore,
                pendingCharactersAfter,
                transcriptNotifyEmitted: false,
                millisecondsSincePreviousNotification: null,
                receiveToApplyMs: receiveToApplyAfterLockMs,
                stateLockWaitMs: stateLockWaitMs,
                stateLockDurationMs: stateLockDurationMs,
                activeRefreshOverlap: activeRefreshOverlap);
            return (true, OpenCodeSessionChangeKind.None, true, false);
        }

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
            return (ignoredInapplicableDelta, OpenCodeSessionChangeKind.None, true, false);
        }

        var changeKind = receiptChangeKind;

        double? applyToNotifyMs = null;
        if (shouldNotify)
        {
            changeKind |= pendingChangeKind;
            applyToNotifyMs = Stopwatch.GetElapsedTime(applyCompletedTimestamp, Stopwatch.GetTimestamp()).TotalMilliseconds;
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

        return (true, changeKind, shouldNotify, capturePendingTerminalBoundary);
    }

    private async Task<TranscriptMutationPublication> DrainPendingStreamingDeltaPublicationAsync(
        string expectedEventSessionId,
        RuntimeEventConnectionOwnership connectionOwnership,
        CancellationToken cancellationToken)
    {
        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            EnsureCurrentEventConnectionOwnership(expectedEventSessionId, connectionOwnership);
            return DrainPendingStreamingDeltaPublication(expectedEventSessionId, connectionOwnership);
        }
        finally
        {
            _stateLock.Release();
        }
    }

    private void ScheduleStreamingDeltaFlush(
        string expectedEventSessionId,
        RuntimeEventConnectionOwnership connectionOwnership)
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
            _streamingDeltaFlushTask = Task.Run(
                () => FlushStreamingDeltaAfterDelayAsync(
                    cts,
                    cts.Token,
                    generation,
                    expectedEventSessionId,
                    connectionOwnership),
                CancellationToken.None);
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
            if (cts is not null || task is not null)
            {
                _streamingDeltaFlushGeneration++;
            }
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

    private async Task FlushStreamingDeltaAfterDelayAsync(
        CancellationTokenSource scheduledCts,
        CancellationToken cancellationToken,
        long generation,
        string expectedEventSessionId,
        RuntimeEventConnectionOwnership connectionOwnership)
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

            await _eventApplicationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                EnsureCurrentEventConnectionOwnership(expectedEventSessionId, connectionOwnership);
                var notificationKind = OpenCodeSessionChangeKind.None;
                var captureTerminalBoundary = false;
                await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
                try
                {
                    EnsureCurrentEventConnectionOwnership(expectedEventSessionId, connectionOwnership);
                    if (generation == _streamingDeltaFlushGeneration
                        && _pendingStreamingDeltaCharacters > 0
                        && string.Equals(_pendingStreamingDeltaSessionId, expectedEventSessionId, StringComparison.Ordinal)
                        && _pendingStreamingDeltaConnectionOwnership == connectionOwnership)
                    {
                        _pendingStreamingDeltaCharacters = 0;
                        _lastStreamingDeltaNotificationUtc = DateTimeOffset.UtcNow;
                        notificationKind = _pendingStreamingDeltaChangeKind;
                        captureTerminalBoundary = _pendingStreamingDeltaTerminalBoundaryCapture;
                        _pendingStreamingDeltaChangeKind = OpenCodeSessionChangeKind.None;
                        _pendingStreamingDeltaTerminalBoundaryCapture = false;
                        _pendingStreamingDeltaSessionId = null;
                        _pendingStreamingDeltaConnectionOwnership = null;
                    }
                }
                finally
                {
                    _stateLock.Release();
                }

                if (notificationKind != OpenCodeSessionChangeKind.None)
                {
                    PublishCommittedProjectionChange(
                        notificationKind,
                        connectionOwnership,
                        expectedEventSessionId);
                    QueueRuntimeTerminalBoundaryCapture(
                        captureTerminalBoundary,
                        expectedEventSessionId,
                        connectionOwnership,
                        cancellationToken);
                }
            }
            finally
            {
                _eventApplicationLock.Release();
            }
        }
        catch (OperationCanceledException) when (
            cancellationToken.IsCancellationRequested
            || !IsCurrentEventConnectionOwnership(expectedEventSessionId, connectionOwnership))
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

    private TranscriptMutationPublication ApplyLiveTranscriptMutation(
        string? expectedEventSessionId = null,
        RuntimeEventConnectionOwnership? connectionOwnership = null)
    {
        ApplyLiveTranscriptMutationReducers();
        var pendingPublication = DrainPendingStreamingDeltaPublication(
            expectedEventSessionId,
            connectionOwnership);
        _lastStreamingDeltaNotificationUtc = DateTimeOffset.MinValue;
        return new TranscriptMutationPublication(
            pendingPublication.ChangeKind,
            pendingPublication.CaptureTerminalBoundary);
    }

    private void ApplyLiveTranscriptMutationReducers()
    {
        _liveTranscriptRevision++;
        PublishLiveTranscriptBaseline();
        RebuildCombinedState();
        UpdateCapabilitiesFromMessages(Messages);
        RefreshRoutedChildPendingInteractionOrder();
        PruneChildTaskActivitySummariesToSafeActiveTasks();
        TryApplySubmittedPromptAssistantActivityState();
    }

    private TranscriptMutationPublication DrainPendingStreamingDeltaPublication(
        string? expectedEventSessionId,
        RuntimeEventConnectionOwnership? connectionOwnership)
    {
        var hasPendingPublication = _pendingStreamingDeltaCharacters > 0
            || _pendingStreamingDeltaChangeKind != OpenCodeSessionChangeKind.None
            || _pendingStreamingDeltaTerminalBoundaryCapture;
        var sameCurrentOwner = hasPendingPublication
            && expectedEventSessionId is { } suppliedSessionId
            && connectionOwnership is { } suppliedOwnership
            && _pendingStreamingDeltaSessionId is { } pendingSessionId
            && _pendingStreamingDeltaConnectionOwnership is { } pendingOwnership
            && IsCurrentEventConnectionOwnership(pendingSessionId, pendingOwnership)
            && string.Equals(suppliedSessionId, pendingSessionId, StringComparison.Ordinal)
            && suppliedOwnership == pendingOwnership;
        var publication = sameCurrentOwner
            ? new TranscriptMutationPublication(
                _pendingStreamingDeltaChangeKind,
                _pendingStreamingDeltaTerminalBoundaryCapture)
            : default;

        _pendingStreamingDeltaCharacters = 0;
        _pendingStreamingDeltaChangeKind = OpenCodeSessionChangeKind.None;
        _pendingStreamingDeltaTerminalBoundaryCapture = false;
        _pendingStreamingDeltaSessionId = null;
        _pendingStreamingDeltaConnectionOwnership = null;
        _ = CancelScheduledStreamingDeltaFlush();
        return publication;
    }

    private long BeginTranscriptAcquisitionEventState(
        long ownerGeneration,
        TranscriptAcquisitionScope scope,
        long startRevision)
    {
        var generation = ++_transcriptAcquisitionGeneration;
        _activeTranscriptAcquisition = new TranscriptAcquisitionEventState(
            generation,
            ownerGeneration,
            scope,
            startRevision);
        return generation;
    }

    private long ReplaceTranscriptAcquisitionEventState(
        long currentGeneration,
        long ownerGeneration,
        TranscriptAcquisitionScope scope,
        long startRevision)
    {
        if (_activeTranscriptAcquisition is not { } current
            || current.Generation != currentGeneration
            || !string.Equals(current.Scope.SessionId, scope.SessionId, StringComparison.Ordinal))
        {
            throw new OperationCanceledException("The transcript acquisition event state retired before same-owner demand replacement.");
        }

        var generation = ++_transcriptAcquisitionGeneration;
        var replacement = new TranscriptAcquisitionEventState(
            generation,
            ownerGeneration,
            scope,
            startRevision);
        replacement.RetainedParents.UnionWith(current.RetainedParents);
        replacement.ClearedParents.UnionWith(current.ClearedParents);
        foreach (var pair in current.OrphanParts)
        {
            replacement.OrphanParts[pair.Key] = pair.Value with { Revision = startRevision + 1 };
        }
        foreach (var pair in current.OrphanDeltas)
        {
            if (replacement.OrphanParts.ContainsKey(pair.Key))
            {
                replacement.OrphanDeltas[pair.Key] = pair.Value;
            }
        }

        _activeTranscriptAcquisition = replacement;
        return generation;
    }

    private void EndTranscriptAcquisitionEventState(long generation)
    {
        if (_activeTranscriptAcquisition?.Generation == generation)
        {
            _activeTranscriptAcquisition = null;
        }
    }

    private bool TryRetainActiveAcquisitionOrphan(
        string messageId,
        string partId,
        JsonElement partElement)
    {
        if (_activeTranscriptAcquisition is not { } acquisition
            || _removedLiveMessageRevisions.ContainsKey(messageId)
            || !CanActiveTranscriptAcquisitionReceiveParent(acquisition, messageId)
            || !TryParseMessagePart(
                partElement,
                OpenCodeTextFormat.PlainText,
                messageId,
                out _))
        {
            return false;
        }

        var key = (messageId, partId);
        acquisition.OrphanParts[key] = new OrphanPartState(partElement.Clone(), _liveTranscriptRevision + 1);
        acquisition.OrphanDeltas.Remove(key);
        MarkLivePartUpdated(messageId, partId);
        _liveTranscriptRevision++;
        return true;
    }

    private bool CanActiveTranscriptAcquisitionReceiveParent(
        TranscriptAcquisitionEventState acquisition,
        string messageId)
    {
        lock (_transcriptAcquisitionSync)
        {
            return CanActiveTranscriptAcquisitionReceiveParentLocked(acquisition, messageId);
        }
    }

    private bool CanActiveTranscriptAcquisitionReceiveParentLocked(
        TranscriptAcquisitionEventState acquisition,
        string messageId)
    {
        if (!string.Equals(acquisition.Scope.SessionId, SessionId, StringComparison.Ordinal))
        {
            return false;
        }

        var ownerCanStillReceiveParent = acquisition.Scope.Kind switch
        {
            TranscriptAcquisitionScopeKind.Baseline or TranscriptAcquisitionScopeKind.CatalogRefresh =>
                _baselineAcquisitionTask is not null
                && _baselineAcquisitionCancellation is { IsCancellationRequested: false },
            TranscriptAcquisitionScopeKind.Region =>
                _selectedRegionAcquisitionTask is not null
                && _selectedRegionCancellation is { IsCancellationRequested: false }
                && _latestSelectedRegionDemand is { } demand
                && !demand.Completion.Task.IsCompleted
                && string.Equals(acquisition.Scope.Identity, demand.Descriptor.MarkerId, StringComparison.Ordinal),
            _ => false,
        };
        return ownerCanStillReceiveParent
            && (acquisition.ExactMessageIds.Contains(messageId)
                || acquisition.Scope.Kind is TranscriptAcquisitionScopeKind.Baseline
                    or TranscriptAcquisitionScopeKind.CatalogRefresh
                    or TranscriptAcquisitionScopeKind.Region);
    }

    private bool ActiveTranscriptAcquisitionContainsMessage(
        TranscriptAcquisitionEventState acquisition,
        OpenCodeMessage message)
    {
        lock (_transcriptAcquisitionSync)
        {
            if (!CanActiveTranscriptAcquisitionReceiveParentLocked(acquisition, message.Id))
            {
                return false;
            }

            if (acquisition.ExactMessageIds.Contains(message.Id))
            {
                return true;
            }

            return acquisition.Scope.Kind switch
            {
                TranscriptAcquisitionScopeKind.Baseline or TranscriptAcquisitionScopeKind.CatalogRefresh =>
                    IsCurrentSeamMessage(message),
                TranscriptAcquisitionScopeKind.Region =>
                    _latestSelectedRegionDemand is { } demand
                    && !demand.Completion.Task.IsCompleted
                    && string.Equals(acquisition.Scope.Identity, demand.Descriptor.MarkerId, StringComparison.Ordinal)
                    && ComparePhysicalPosition(
                        message.CreatedAt,
                        message.Id,
                        demand.Descriptor.StartCreatedAt,
                        demand.Descriptor.StartMessageId) >= 0
                    && ComparePhysicalPosition(
                        message.CreatedAt,
                        message.Id,
                        demand.Descriptor.MarkerCreatedAt,
                        demand.Descriptor.MarkerId) < 0,
                _ => false,
            };
        }
    }

    private bool TryAppendActiveAcquisitionOrphanDelta(
        string messageId,
        string partId,
        string delta)
    {
        if (_activeTranscriptAcquisition is not { } acquisition
            || !CanActiveTranscriptAcquisitionReceiveParent(acquisition, messageId)
            || !acquisition.OrphanParts.ContainsKey((messageId, partId)))
        {
            return false;
        }

        var key = (messageId, partId);
        acquisition.OrphanParts[key] = acquisition.OrphanParts[key] with
        {
            Revision = _liveTranscriptRevision + 1,
        };
        acquisition.OrphanDeltas[key] = acquisition.OrphanDeltas.TryGetValue(key, out var existing)
            ? existing + delta
            : delta;
        MarkLivePartUpdated(messageId, partId);
        _liveTranscriptRevision++;
        return true;
    }

    private void PromoteActiveAcquisitionOrphans(string messageId)
    {
        if (_activeTranscriptAcquisition is not { } acquisition)
        {
            return;
        }

        var messageIndex = FindLiveMessageIndex(messageId);
        if (messageIndex < 0)
        {
            return;
        }

        var message = _liveMessages[messageIndex];
        if (!ActiveTranscriptAcquisitionContainsMessage(acquisition, message))
        {
            return;
        }

        var partIds = GetLivePartIds(message.Id, message.Parts.Count);
        var parts = message.Parts.ToList();
        var changed = false;
        foreach (var pair in acquisition.OrphanParts
                     .Where(pair => string.Equals(pair.Key.MessageId, messageId, StringComparison.Ordinal))
                     .ToArray())
        {
            acquisition.OrphanParts.Remove(pair.Key);
            acquisition.OrphanDeltas.Remove(pair.Key, out var delta);
            if (_removedLivePartRevisionsByMessageId.TryGetValue(messageId, out var removedParts)
                && removedParts.ContainsKey(pair.Key.PartId)
                || !TryParseMessagePart(
                    pair.Value.Element,
                    GetDefaultTextFormat(message.Role),
                    messageId,
                    out var part))
            {
                continue;
            }

            part = AppendTextDelta(part, delta);
            var partIndex = partIds.FindIndex(id => string.Equals(id, pair.Key.PartId, StringComparison.Ordinal));
            if (partIndex >= 0 && partIndex < parts.Count)
            {
                parts[partIndex] = part;
            }
            else
            {
                partIndex = GetPartInsertIndex(partIds, pair.Key.PartId);
                partIds.Insert(partIndex, pair.Key.PartId);
                parts.Insert(partIndex, part);
            }

            ClearLivePartRemovalTombstone(messageId, pair.Key.PartId);
            changed = true;
        }

        if (changed)
        {
            ReplaceLiveMessagePartList(
                messageIndex,
                message with { Parts = new ReadOnlyCollection<OpenCodeMessagePart>(parts) },
                partIds);
        }
    }

    private static OpenCodeMessagePart AppendTextDelta(OpenCodeMessagePart part, string? delta) =>
        string.IsNullOrEmpty(delta)
            ? part
            : part switch
            {
                OpenCodeTextMessagePart text => text with { Text = text.Text + delta },
                OpenCodeReasoningMessagePart reasoning => reasoning with { Text = reasoning.Text + delta },
                _ => part,
            };

    private void MarkLiveMessageUpdated(string messageId)
    {
        _liveMessageUpdateRevisions[messageId] = _liveTranscriptRevision + 1;
    }

    private void MarkLivePartUpdated(string messageId, string partId)
    {
        if (!_livePartUpdateRevisionsByMessageId.TryGetValue(messageId, out var revisions))
        {
            revisions = new Dictionary<string, long>(StringComparer.Ordinal);
            _livePartUpdateRevisionsByMessageId[messageId] = revisions;
        }

        revisions[partId] = _liveTranscriptRevision + 1;
        if (_activeTranscriptAcquisition is { } acquisition
            && FindLiveMessageIndex(messageId) >= 0)
        {
            acquisition.RetainedParents.Add(messageId);
        }
    }

    private void ClearLiveMessageUpdateState(string messageId)
    {
        _liveMessageUpdateRevisions.Remove(messageId);
        _livePartUpdateRevisionsByMessageId.Remove(messageId);
    }

    private void ClearLivePartUpdateState(string messageId, string partId)
    {
        if (_livePartUpdateRevisionsByMessageId.TryGetValue(messageId, out var revisions))
        {
            revisions.Remove(partId);
            if (revisions.Count == 0)
            {
                _livePartUpdateRevisionsByMessageId.Remove(messageId);
            }
        }

        _liveTextDeltaAccumulators.Remove((messageId, partId));
    }

    private void MarkLiveMessageRemoved(string messageId, bool publishRetirementSnapshot = true)
    {
        _removedLiveMessageRevisions[messageId] = _liveTranscriptRevision;
        if (publishRetirementSnapshot)
        {
            PublishPhysicalRetirementSnapshot();
        }
        _removedLivePartRevisionsByMessageId.Remove(messageId);
        if (_activeTranscriptAcquisition is { } acquisition)
        {
            acquisition.ClearedParents.Add(messageId);
            foreach (var key in acquisition.OrphanParts.Keys
                         .Where(key => string.Equals(key.MessageId, messageId, StringComparison.Ordinal))
                         .ToArray())
            {
                acquisition.OrphanParts.Remove(key);
                acquisition.OrphanDeltas.Remove(key);
            }
        }
    }

    private void MarkLivePartRemoved(string messageId, string partId)
    {
        if (!_removedLivePartRevisionsByMessageId.TryGetValue(messageId, out var partRevisions))
        {
            partRevisions = new Dictionary<string, long>(StringComparer.Ordinal);
            _removedLivePartRevisionsByMessageId[messageId] = partRevisions;
        }

        partRevisions[partId] = _liveTranscriptRevision;
        if (_activeTranscriptAcquisition is { } acquisition)
        {
            acquisition.RetainedParents.Add(messageId);
            acquisition.OrphanParts.Remove((messageId, partId));
            acquisition.OrphanDeltas.Remove((messageId, partId));
        }
    }

    private void ClearLiveMessageRemovalTombstone(string messageId)
    {
        ClearLiveMessageRemovalTombstones([messageId]);
    }

    private void ClearLiveMessageRemovalTombstones(
        IEnumerable<string>? messageIds,
        bool publishRetirementSnapshot = true)
    {
        if (messageIds is null)
        {
            return;
        }

        var changed = false;
        foreach (var messageId in messageIds)
        {
            changed |= _removedLiveMessageRevisions.Remove(messageId);
        }

        if (changed && publishRetirementSnapshot)
        {
            PublishPhysicalRetirementSnapshot();
        }
    }

    private void PublishPhysicalRetirementSnapshot()
    {
        _physicallyRetiredTranscriptOwnerIds = _removedLiveMessageRevisions.Keys.ToFrozenSet(StringComparer.Ordinal);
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

        next.Add(message);

        return next.ToReadOnly();
    }

    private bool IsActiveSubmittedPromptMessageId(string messageId)
    {
        return _activeSubmittedPromptTurn?.MatchesMessageId(messageId) == true;
    }

    private bool IsActiveSubmittedPromptAccepted(string messageId)
    {
        return _activeSubmittedPromptTurn is { Accepted: true } turn && turn.MatchesMessageId(messageId);
    }

    private async Task<OpenCodeSessionChangeKind> CompleteActiveSubmittedPromptSubmitAsync(
        string messageId,
        RuntimeEventWriteAdmission writeAdmission,
        CancellationToken cancellationToken)
    {
        var commit = await MutatePublicStateAsync(
            () =>
            {
                EnsureEventWriteResponseOwnership(writeAdmission);
                if (_activeSubmittedPromptTurn?.MatchesMessageId(messageId) == true)
                {
                    _activeSubmittedPromptTurn.MarkSubmitCompleted();
                }
                return true;
            },
            cancellationToken).ConfigureAwait(false);
        return commit.ChangeKind;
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

        parts[slotIndex] = part;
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
        ClearLiveMessageUpdateState(turn.PublicSubmittedMessageId);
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
        ClearLiveMessageUpdateState(turn.PublicSubmittedMessageId);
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

    private async Task<OpenCodeSessionChangeKind> MarkLatestSubmittedPromptCancelledAsync(CancellationToken cancellationToken)
    {
        var commit = await MutatePublicStateAsync(
            () =>
            {
                _cancelledPromptMessageId = _latestSubmittedPromptMessageId;
                if (!string.IsNullOrWhiteSpace(_latestSubmittedPromptMessageId))
                {
                    ClearActiveSubmittedPromptTurn(_latestSubmittedPromptMessageId);
                }
                return true;
            },
            cancellationToken).ConfigureAwait(false);
        return commit.ChangeKind;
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

    private void QueueRefresh(
        OpenCodeSessionChangeKind kind,
        string source = "queued-refresh",
        RuntimeRefreshPlan? plan = null,
        string? expectedEventSessionId = null,
        RuntimeEventConnectionOwnership? connectionOwnership = null,
        CancellationToken eventCancellationToken = default)
    {
        if (_disposed
            || State == OpenCodeSessionState.Faulted
            && Interlocked.Read(ref _terminalFaultRefreshGeneration) == Interlocked.Read(ref _refreshGeneration))
        {
            return;
        }

        if (expectedEventSessionId is not null && connectionOwnership is { } ownership)
        {
            EnsureCurrentEventConnectionOwnership(expectedEventSessionId, ownership);
        }

        var requestedPlan = plan ?? InferRefreshPlan(kind, source, direct: false);
        lock (_refreshSync)
        {
            if (_refreshQueued != 0
                && !QueuedRefreshOwnershipMatches(expectedEventSessionId, connectionOwnership))
            {
                RecordDiagnosticEvent("refresh", null, null, "ignored-owner-mismatch", null, null, kind.ToString(), null);
                return;
            }

            if (_refreshQueued == 0)
            {
                _diagnosticRefreshQueueSequence = Interlocked.Increment(ref _diagnosticRefreshSummarySequence);
                _diagnosticRefreshQueuedAtUtc = DateTimeOffset.UtcNow;
                _diagnosticQueuedRefreshSource = source;
                _diagnosticQueuedRefreshCoalescedCount = 0;
                _queuedRefreshEventSessionId = expectedEventSessionId;
                _queuedRefreshConnectionOwnership = connectionOwnership;
                _queuedRefreshConnectionCancellationToken = eventCancellationToken;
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
            string? expectedEventSessionId;
            RuntimeEventConnectionOwnership? connectionOwnership;
            CancellationToken eventCancellationToken;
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
                expectedEventSessionId = _queuedRefreshEventSessionId;
                connectionOwnership = _queuedRefreshConnectionOwnership;
                eventCancellationToken = _queuedRefreshConnectionCancellationToken;
                _queuedRefreshKind = OpenCodeSessionChangeKind.None;
                _queuedRefreshPlan = RuntimeRefreshPlan.None;
                _refreshQueued = 0;
                _diagnosticRefreshQueueSequence = 0;
                _diagnosticRefreshQueuedAtUtc = null;
                _diagnosticQueuedRefreshSource = "unknown";
                _diagnosticQueuedRefreshCoalescedCount = 0;
                _queuedRefreshEventSessionId = null;
                _queuedRefreshConnectionOwnership = null;
                _queuedRefreshConnectionCancellationToken = default;
            }

            if (refreshKind == OpenCodeSessionChangeKind.None)
            {
                continue;
            }

            try
            {
                if (expectedEventSessionId is not null
                    && connectionOwnership is { } ownership
                    && (eventCancellationToken.IsCancellationRequested
                        || !IsCurrentEventConnectionOwnership(expectedEventSessionId, ownership)))
                {
                    continue;
                }

                var refreshCancellationToken = connectionOwnership is null
                    ? cancellationToken
                    : eventCancellationToken;

                await RefreshAllAsync(
                    refreshKind,
                    refreshCancellationToken,
                    source,
                    direct: false,
                    refreshSequence: refreshSequence,
                    queuedAtUtc: queuedAtUtc,
                    coalescedCount: coalescedCount,
                    debounceWaitMs: null,
                    routePlan: refreshPlan,
                    refreshConnectionOwnership: connectionOwnership).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (
                !cancellationToken.IsCancellationRequested
                && expectedEventSessionId is not null
                && connectionOwnership is { } retiredOwnership
                && (eventCancellationToken.IsCancellationRequested
                    || !IsCurrentEventConnectionOwnership(expectedEventSessionId, retiredOwnership)))
            {
            }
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

    private void ClearQueuedRefresh()
    {
        lock (_refreshSync)
        {
            _queuedRefreshKind = OpenCodeSessionChangeKind.None;
            _queuedRefreshPlan = RuntimeRefreshPlan.None;
            _queuedRefreshEventSessionId = null;
            _queuedRefreshConnectionOwnership = null;
            _queuedRefreshConnectionCancellationToken = default;
            _refreshQueued = 0;
        }
    }

    private bool QueuedRefreshOwnershipMatches(
        string? expectedEventSessionId,
        RuntimeEventConnectionOwnership? connectionOwnership)
    {
        if (_queuedRefreshConnectionOwnership is not { } currentOwnership)
        {
            return connectionOwnership is null && expectedEventSessionId is null;
        }

        return connectionOwnership is { } incomingOwnership
            && currentOwnership == incomingOwnership
            && string.Equals(_queuedRefreshEventSessionId, expectedEventSessionId, StringComparison.Ordinal);
    }

    private static RuntimeRefreshPlan CreateRefreshPlan(RuntimeRefreshPlanKind kind)
    {
        return kind switch
        {
            RuntimeRefreshPlanKind.TargetedStatus => new RuntimeRefreshPlan(kind, RuntimeRefreshRoute.Status),
            RuntimeRefreshPlanKind.TargetedChildren => new RuntimeRefreshPlan(kind, RuntimeRefreshRoute.Children),
            RuntimeRefreshPlanKind.TargetedApprovalQuestion => new RuntimeRefreshPlan(kind, RuntimeRefreshRoute.Status | RuntimeRefreshRoute.Approval | RuntimeRefreshRoute.Question),
            RuntimeRefreshPlanKind.ChildOperatorRepair => new RuntimeRefreshPlan(
                kind,
                RuntimeRefreshRoute.Messages
                    | RuntimeRefreshRoute.Status
                    | RuntimeRefreshRoute.Approval
                    | RuntimeRefreshRoute.Question
                    | RuntimeRefreshRoute.Children,
                SuppressRoutedChildApprovalReuse: true),
            RuntimeRefreshPlanKind.TaskProgress => new RuntimeRefreshPlan(kind, RuntimeRefreshRoute.Todo),
            RuntimeRefreshPlanKind.SlowReconcile => new RuntimeRefreshPlan(kind, RuntimeRefreshRoute.SessionInfo | RuntimeRefreshRoute.Status | RuntimeRefreshRoute.Todo | RuntimeRefreshRoute.Children),
            RuntimeRefreshPlanKind.RuntimeAction => new RuntimeRefreshPlan(kind, RuntimeRefreshRoute.SessionInfo | RuntimeRefreshRoute.Messages | RuntimeRefreshRoute.Status | RuntimeRefreshRoute.Children),
            RuntimeRefreshPlanKind.FinalReconcile => new RuntimeRefreshPlan(kind, RuntimeRefreshRoute.All),
            RuntimeRefreshPlanKind.FullReconcile => new RuntimeRefreshPlan(kind, RuntimeRefreshRoute.All),
            RuntimeRefreshPlanKind.Coalesced => new RuntimeRefreshPlan(kind, RuntimeRefreshRoute.None),
            _ => RuntimeRefreshPlan.None,
        };
    }

    private static RuntimeRefreshPlan CreateChildLifecycleReconcilePlan()
    {
        return CreateRefreshPlan(RuntimeRefreshPlanKind.TargetedChildren);
    }

    private static RuntimeRefreshPlan CreateInteractionResponseRefreshPlan(
        bool suppressRoutedChildApprovalReuse = false)
    {
        return new RuntimeRefreshPlan(
            RuntimeRefreshPlanKind.TargetedApprovalQuestion,
            RuntimeRefreshRoute.Approval | RuntimeRefreshRoute.Question,
            suppressRoutedChildApprovalReuse);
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

        return CreateRefreshPlan(RuntimeRefreshPlanKind.TargetedStatus);
    }

    private static bool HasRefreshRoute(RuntimeRefreshPlan plan, RuntimeRefreshRoute route)
    {
        return (plan.Routes & route) == route;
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
                RuntimeRefreshRoute.Messages => "session.transcript-baseline",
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
        RuntimeEventConnectionOwnership? refreshConnectionOwnership = null)
    {
        var result = await RefreshAllCoreAsync(
            kind,
            cancellationToken,
            source,
            direct,
            refreshSequence,
            queuedAtUtc,
            coalescedCount,
            debounceWaitMs,
            routePlan,
            refreshConnectionOwnership: refreshConnectionOwnership).ConfigureAwait(false);
        await PublishRefreshResultAsync(result, cancellationToken).ConfigureAwait(false);
    }

    private async Task<RuntimeRefreshResult> RefreshAllCoreAsync(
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
        long? terminalEventLoopGeneration = null,
        RuntimeEventConnectionOwnership? refreshConnectionOwnership = null,
        bool reusePersistedAlwaysApprovals = true)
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
        var preflightStateLockWaitMs = 0d;
        var preflightStateLockDurationMs = 0d;
        var mergeStateLockWaitMs = 0d;
        var mergeStateLockDurationMs = 0d;
        double? routeFanOutDurationMs = null;
        double? recoverableSnapshotDurationMs = null;
        double? catalogSubscriptionDurationMs = null;
        var refreshStartedOperatorStateRevision = 0L;
        var shouldCaptureCompletedStableRepair = false;
        var summaryStatus = "cancelled";
        var refreshLockAcquired = false;
        var operationApplicationLockAcquired = false;
        Exception? pendingException = null;
        Exception? terminalRefreshException = null;
        var disposeTerminalCatalogSubscription = false;
        var messagesBefore = 0;
        var changedKind = OpenCodeSessionChangeKind.None;
        var startCatalogSubscription = false;
        var skipRouteFanOut = false;
        var shouldCaptureOperatorState = false;
        var admitRevertBaseline = false;
        PendingApprovalLoadResult? approvalResultForReuse = null;
        var approvalReuseOperatorRevision = 0L;
        OpenCodeMessage? terminalPromptMessageToPersist = null;
        var captureRefreshTerminalBoundary = false;
        var terminalExpectedSessionId = HasActiveSession ? SessionId : null;
        var terminalConnectionOwnership = refreshConnectionOwnership
            ?? (terminalEventLoopGeneration is { } eventLoopGeneration
                ? new RuntimeEventConnectionOwnership(eventLoopGeneration, CaptureCurrentEventConnectionEpoch())
                : null);
        var terminalExpectation = new RuntimeTerminalBoundaryExpectation(
            EventLoopGeneration: terminalConnectionOwnership?.EventLoopGeneration,
            ConnectionEpoch: terminalConnectionOwnership?.ConnectionEpoch,
            RefreshGeneration: Interlocked.Read(ref _refreshGeneration));
        var publicationSessionId = terminalExpectedSessionId ?? string.Empty;
        var publicationRefreshGeneration = terminalExpectation.RefreshGeneration ?? Interlocked.Read(ref _refreshGeneration);
        var requiresOperationOperatorFence = mutationLockAlreadyHeld
            && refreshConnectionOwnership is not null
            && (HasRefreshRoute(plan, RuntimeRefreshRoute.Approval)
                || HasRefreshRoute(plan, RuntimeRefreshRoute.Question));
        var deferOperationOperatorFence = requiresOperationOperatorFence
            && (plan.Routes & ~(RuntimeRefreshRoute.Approval | RuntimeRefreshRoute.Question)) != RuntimeRefreshRoute.None;
        try
        {
            await _refreshLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            refreshLockAcquired = true;
            refreshLockWaitMs = Stopwatch.GetElapsedTime(refreshLockWaitStarted, Stopwatch.GetTimestamp()).TotalMilliseconds;
            if (requiresOperationOperatorFence && !deferOperationOperatorFence)
            {
                await _eventApplicationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
                operationApplicationLockAcquired = true;
            }
            var sessionId = string.Empty;
            var refreshGeneration = 0L;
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
                RecordDiagnosticRefresh("start", kind, messagesBefore, messagesBefore, null);
                EnsureRuntimeInitialized();
                if (refreshConnectionOwnership is { } preflightConnectionOwnership)
                {
                    EnsureCurrentEventConnectionOwnership(SessionId, preflightConnectionOwnership);
                }
                if (!HasActiveSession)
                {
                    var before = BeginPublicStateCommitUnderLock();
                    SetState(OpenCodeSessionState.Ready, "Runtime ready");
                    changedKind = (kind & OpenCodeSessionChangeKind.SessionCatalog)
                        | CompletePublicStateCommitUnderLock(before);
                    summaryStatus = "no-active";
                    skipRouteFanOut = true;
                    RecordDiagnosticRefresh("complete", kind, messagesBefore, Messages.Count, null);
                }
                else
                {
                    sessionId = SessionId;
                    refreshGeneration = _refreshGeneration;
                    publicationSessionId = sessionId;
                    publicationRefreshGeneration = refreshGeneration;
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

            if (skipRouteFanOut && changedKind != OpenCodeSessionChangeKind.None)
            {
                PublishCommittedProjectionChange(changedKind);
                changedKind = OpenCodeSessionChangeKind.None;
            }

            if (!skipRouteFanOut)
            {
                var routeFanOutStarted = Stopwatch.GetTimestamp();
                Task<UpstreamSessionInfo>? sessionInfoTask = null;
                Task<TranscriptBaselineAcquisitionResult>? messagesTask = null;
                Task<UpstreamSessionStatus>? statusTask = null;
                Task<PendingApprovalLoadResult>? approvalTask = null;
                Task<PendingQuestionLoadResult>? questionTask = null;
                Task<TodoItemsLoadResult>? todoTask = null;
                Task<ChildSessionReferencesLoadResult>? childrenTask = null;

                if (HasRefreshRoute(plan, RuntimeRefreshRoute.Messages))
                {
                    messagesTask = MeasureDiagnosticRouteAsync("session.transcript-baseline", () => LoadTranscriptBaselineSnapshotAsync(cancellationToken), routeSummaries, static result => result.Snapshot.Messages.Count);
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

                if (HasRefreshRoute(plan, RuntimeRefreshRoute.Todo))
                {
                    todoTask = MeasureDiagnosticSlowLaneRouteAsync("todo", () => FetchTodoItemsAsync(sessionId, taskProgressRouteState, cancellationToken), routeSummaries, slowLaneDiagnostics, static result => result.Items.Count, cancellationToken);
                }

                if (deferOperationOperatorFence)
                {
                    var preOperatorRouteTasks = new Task?[]
                    {
                        sessionInfoTask,
                        messagesTask,
                        statusTask,
                        todoTask,
                        childrenTask,
                    }.Where(static task => task is not null).Cast<Task>().ToArray();
                    if (preOperatorRouteTasks.Length > 0)
                    {
                        await Task.WhenAll(preOperatorRouteTasks).ConfigureAwait(false);
                    }

                    await _eventApplicationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
                    operationApplicationLockAcquired = true;
                    await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
                    try
                    {
                        if (!IsRefreshPublicationOwnerCurrent(
                                sessionId,
                                refreshGeneration,
                                refreshConnectionOwnership))
                        {
                            throw new OperationCanceledException(
                                "The refresh publication owner retired before operator routes could be loaded.");
                        }

                        refreshStartedOperatorStateRevision = _operatorStateRevision;
                    }
                    finally
                    {
                        _stateLock.Release();
                    }
                }

                if (HasRefreshRoute(plan, RuntimeRefreshRoute.Approval))
                {
                    approvalTask = MeasureDiagnosticRouteAsync(
                        "permission",
                        () => LoadPendingApprovalAsync(cancellationToken),
                        routeSummaries,
                        static result => result.Active is null ? 0 : 1);
                }

                if (HasRefreshRoute(plan, RuntimeRefreshRoute.Question))
                {
                    questionTask = MeasureDiagnosticRouteAsync("question", () => LoadPendingQuestionAsync(cancellationToken), routeSummaries, static result => result.Active is null ? 0 : 1);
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
                            var earlyApplicationLockAcquired = false;
                            if (refreshConnectionOwnership is not null && !operationApplicationLockAcquired)
                            {
                                await _eventApplicationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
                                earlyApplicationLockAcquired = true;
                            }
                            try
                            {
                                var earlyChangeKind = OpenCodeSessionChangeKind.None;
                                var earlyMergeStateLockWaitStarted = Stopwatch.GetTimestamp();
                                await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
                                mergeStateLockWaitMs += Stopwatch.GetElapsedTime(earlyMergeStateLockWaitStarted, Stopwatch.GetTimestamp()).TotalMilliseconds;
                                var earlyMergeStateLockStarted = Stopwatch.GetTimestamp();
                                try
                                {
                                    if (IsRefreshPublicationOwnerCurrent(
                                            sessionId,
                                            refreshGeneration,
                                            refreshConnectionOwnership)
                                        && Interlocked.Read(ref _childrenRevision) == refreshStartedChildrenRevision)
                                    {
                                        var before = BeginPublicStateCommitUnderLock();
                                        startCatalogSubscription |= ApplyChildSessionReferencesLoadResult(childrenTask.Result);
                                        earlyChangeKind = CompletePublicStateCommitUnderLock(before);
                                    }
                                }
                                finally
                                {
                                    mergeStateLockDurationMs += Stopwatch.GetElapsedTime(earlyMergeStateLockStarted, Stopwatch.GetTimestamp()).TotalMilliseconds;
                                    _stateLock.Release();
                                }

                                PublishCommittedProjectionChange(
                                    earlyChangeKind,
                                    refreshConnectionOwnership,
                                    sessionId);

                            }
                            finally
                            {
                                if (earlyApplicationLockAcquired)
                                {
                                    _eventApplicationLock.Release();
                                }
                            }
                        }
                    }

                    await allRouteTasks.ConfigureAwait(false);
                }

                routeFanOutDurationMs = Stopwatch.GetElapsedTime(routeFanOutStarted, Stopwatch.GetTimestamp()).TotalMilliseconds;
                var loadedBaseline = messagesTask?.Result;
                LiveMessageSnapshot? loadedMessages = loadedBaseline?.Snapshot;
                if (loadedMessages is not null)
                {
                    shouldCaptureCompletedStableRepair = statusTask is not null && loadedMessages.Messages.Count > 0;
                }

                var mergeApplicationLockAcquired = false;
                var mergeChangeKind = OpenCodeSessionChangeKind.None;
                if (refreshConnectionOwnership is not null && !operationApplicationLockAcquired)
                {
                    await _eventApplicationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
                    mergeApplicationLockAcquired = true;
                }
                try
                {
                    var mergeStateLockWaitStarted = Stopwatch.GetTimestamp();
                    await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
                    mergeStateLockWaitMs = Stopwatch.GetElapsedTime(mergeStateLockWaitStarted, Stopwatch.GetTimestamp()).TotalMilliseconds;
                    var mergeStateLockStarted = Stopwatch.GetTimestamp();
                    try
                    {
                        if (!IsRefreshPublicationOwnerCurrent(
                            sessionId,
                            refreshGeneration,
                            refreshConnectionOwnership))
                        {
                            summaryStatus = "cancelled";
                            pendingException = new OperationCanceledException(
                                "The refresh publication owner retired before route state could be merged.");
                            RecordDiagnosticRefresh("cancelled", kind, messagesBefore, Messages.Count, null);
                        }
                        else
                        {
                            var before = BeginPublicStateCommitUnderLock();
                        if (sessionInfoTask is not null
                            && Interlocked.Read(ref _sessionInfoRevision) == refreshStartedSessionInfoRevision)
                        {
                            var sessionInfo = sessionInfoTask.Result;
                            _shareUri = sessionInfo.ShareUri;
                            ApplyAcceptedRevertCutoff(
                                sessionInfo.RevertMessageId,
                                sessionInfo.RevertPartId,
                                out var admitCurrentRevertBaseline);
                            admitRevertBaseline |= admitCurrentRevertBaseline;
                            Capabilities = ApplySessionScopedCapabilities(Capabilities);
                            _ = UpdateTitle(sessionInfo.Title);
                        }

                        RebuildCombinedState();
                        if (childrenTask is not null
                            && Interlocked.Read(ref _childrenRevision) == refreshStartedChildrenRevision)
                        {
                            startCatalogSubscription |= ApplyChildSessionReferencesLoadResult(childrenTask.Result);
                        }

                        PruneChildTaskActivitySummariesToSafeActiveTasks();

                        var canApplyOperatorResults = _operatorStateRevision == refreshStartedOperatorStateRevision;
                        // Pending operator fields and their routed order must be reflected
                        // before status derives the visible waiting state.
                        {
                                var appliedOperatorResult = false;
                                if (approvalTask is not null)
                                {
                                    var approvalResult = approvalTask.Result;
                                    var approval = approvalResult.Active;
                                    if (canApplyOperatorResults)
                                    {
                                        _livePendingApproval = approval;
                                        _liveRoutedChildPendingApprovals = SelectRoutableChildApprovals(approvalResult.Requests);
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
                                        _livePendingQuestion = question;
                                        _liveRoutedChildPendingQuestions = SelectRoutableChildQuestions(questionTask.Result.Requests);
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
                                    if (reusePersistedAlwaysApprovals
                                        && approvalTask is not null
                                        && !string.Equals(source, "event-baseline", StringComparison.Ordinal))
                                    {
                                        approvalResultForReuse = approvalTask.Result;
                                        approvalReuseOperatorRevision = _operatorStateRevision;
                                    }
                                }
                        }
                        RebuildCombinedState();

                        if (todoTask is not null
                            && Interlocked.Read(ref _todoRevision) == refreshStartedTodoRevision)
                        {
                            var todoResult = todoTask.Result;
                            if (todoResult.RouteState is { } todoRouteState)
                            {
                                SetRouteState(RuntimeRoute.TaskProgress, todoRouteState);
                            }

                            TodoItems = todoResult.Items;
                        }

                        if (statusTask is not null
                            && Interlocked.Read(ref _statusRevision) == refreshStartedStatusRevision)
                        {
                            ApplyStatus(
                                statusTask.Result,
                                out terminalPromptMessageToPersist,
                                out var statusCaptureTerminalBoundary,
                                sessionId,
                                refreshConnectionOwnership);
                            captureRefreshTerminalBoundary |= statusCaptureTerminalBoundary;
                        }
                        else if (loadedMessages is not null)
                        {
                            ApplyStatus(
                                GetCurrentUpstreamStatus(),
                                out terminalPromptMessageToPersist,
                                out var statusCaptureTerminalBoundary,
                                sessionId,
                                refreshConnectionOwnership);
                            captureRefreshTerminalBoundary |= statusCaptureTerminalBoundary;
                        }
                        else if (approvalTask is not null || questionTask is not null)
                        {
                            ApplyStatus(
                                GetCurrentUpstreamStatus(),
                                out terminalPromptMessageToPersist,
                                out var statusCaptureTerminalBoundary,
                                sessionId,
                                refreshConnectionOwnership);
                            captureRefreshTerminalBoundary |= statusCaptureTerminalBoundary;
                        }

                        if (loadedMessages is not null)
                        {
                            UpdateCapabilitiesFromMessages(Messages);
                            RefreshRoutedChildPendingInteractionOrder();
                        }

                            mergeChangeKind = (kind & OpenCodeSessionChangeKind.SessionCatalog)
                                | CompletePublicStateCommitUnderLock(before);

                            summaryStatus = "complete";
                            RecordDiagnosticRefresh("complete", kind, messagesBefore, Messages.Count, null);
                        }
                    }
                    finally
                    {
                        mergeStateLockDurationMs = Stopwatch.GetElapsedTime(mergeStateLockStarted, Stopwatch.GetTimestamp()).TotalMilliseconds;
                        _stateLock.Release();
                    }

                    PublishCommittedProjectionChange(
                        mergeChangeKind,
                        refreshConnectionOwnership,
                        sessionId);

                }
                finally
                {
                    if (mergeApplicationLockAcquired)
                    {
                        _eventApplicationLock.Release();
                    }
                }

                if (summaryStatus == "complete"
                    && refreshConnectionOwnership is { } completedConnectionOwnership)
                {
                    EnsureCurrentEventConnectionOwnership(sessionId, completedConnectionOwnership);
                }
                if (summaryStatus == "complete" && admitRevertBaseline)
                {
                    RuntimeEventConnectionOwnership retainedDemandOwnership;
                    try
                    {
                        retainedDemandOwnership = refreshConnectionOwnership
                            ?? CaptureCurrentEventConnectionOwnership();
                    }
                    catch (OperationCanceledException)
                    {
                        retainedDemandOwnership = default;
                    }

                    if (retainedDemandOwnership.ConnectionEpoch > 0)
                    {
                        AdmitRetainedTranscriptBaselineDemand(sessionId, retainedDemandOwnership);
                    }
                }
                if (summaryStatus == "complete" && (ShouldCaptureRecoverableSnapshot(plan) || shouldCaptureOperatorState || shouldCaptureCompletedStableRepair))
                {
                    var recoverableStarted = Stopwatch.GetTimestamp();
                    await CaptureRecoverableBoundaryAsync(
                        cancellationToken,
                        refreshConnectionOwnership is null ? null : sessionId,
                        refreshConnectionOwnership).ConfigureAwait(false);
                    recoverableSnapshotDurationMs = Stopwatch.GetElapsedTime(recoverableStarted, Stopwatch.GetTimestamp()).TotalMilliseconds;
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            summaryStatus = "cancelled";
            RecordDiagnosticRefresh("cancelled", kind, messagesBefore, Messages.Count, null);
            pendingException = new OperationCanceledException(cancellationToken);
        }
        catch (OperationCanceledException exception) when (
            refreshConnectionOwnership is { } retiredConnectionOwnership
            && !IsCurrentEventConnectionOwnership(
                publicationSessionId,
                retiredConnectionOwnership))
        {
            summaryStatus = "cancelled";
            RecordDiagnosticRefresh("cancelled", kind, messagesBefore, Messages.Count, null);
            pendingException = exception;
        }
        catch (Exception ex) when (refreshLockAcquired)
        {
            terminalRefreshException = ex;
        }
        finally
        {
            if (operationApplicationLockAcquired)
            {
                _eventApplicationLock.Release();
            }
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
                         mutationLockAlreadyHeld: mutationLockAlreadyHeld,
                         expectation: terminalExpectation,
                         notificationOwnership: terminalConnectionOwnership,
                         closeEventLoop: true).ConfigureAwait(false))
            {
                disposeTerminalCatalogSubscription = true;
            }

            summaryStatus = "failed";
            terminalPromptMessageToPersist = null;
            startCatalogSubscription = false;
            RecordDiagnosticRefresh("failed", kind, messagesBefore, Messages.Count, error);
        }

        if (disposeTerminalCatalogSubscription)
        {
            await DisposeCatalogGlobalEventSubscriptionAsync().ConfigureAwait(false);
        }

        if (pendingException is null)
        {
            var catalogStarted = Stopwatch.GetTimestamp();
            try
            {
                if (refreshConnectionOwnership is { } deferredConnectionOwnership)
                {
                    EnsureCurrentEventConnectionOwnership(
                        publicationSessionId,
                        deferredConnectionOwnership);
                }
                await ApplyDeferredCatalogSubscriptionAsync(startCatalogSubscription, cancellationToken).ConfigureAwait(false);
                if (refreshConnectionOwnership is { } completedDeferredConnectionOwnership)
                {
                    EnsureCurrentEventConnectionOwnership(
                        publicationSessionId,
                        completedDeferredConnectionOwnership);
                }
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
                RecordDiagnosticRefresh("cancelled", kind, messagesBefore, Messages.Count, null);
                pendingException = ex;
            }
            catch (Exception ex)
            {
                summaryStatus = "failed";
                catalogSubscriptionDurationMs = startCatalogSubscription
                    ? Stopwatch.GetElapsedTime(catalogStarted, Stopwatch.GetTimestamp()).TotalMilliseconds
                    : null;
                RecordDiagnosticRefresh("failed", kind, messagesBefore, Messages.Count, ex.Message);
                pendingException = ex;
            }
        }

        if (pendingException is not null)
        {
            ExceptionDispatchInfo.Capture(pendingException).Throw();
        }

        if (reusePersistedAlwaysApprovals
            && summaryStatus == "complete"
            && approvalResultForReuse is not null)
        {
            var approvalReusePublication = await ReusePersistedAlwaysApprovalsAsync(
                approvalReuseOperatorRevision,
                plan.SuppressRoutedChildApprovalReuse,
                publicationSessionId,
                publicationRefreshGeneration,
                refreshConnectionOwnership,
                mutationLockAlreadyHeld,
                cancellationToken).ConfigureAwait(false);
            changedKind |= approvalReusePublication.ChangeKind;
            captureRefreshTerminalBoundary |= approvalReusePublication.CaptureTerminalBoundary;
        }

        var publishableChangeKind = (summaryStatus is "complete" or "no-active")
            && terminalRefreshException is null
                ? changedKind
                : OpenCodeSessionChangeKind.None;
        return new RuntimeRefreshResult(
            publishableChangeKind,
            publicationSessionId,
            publicationRefreshGeneration,
            refreshConnectionOwnership,
            (summaryStatus is "complete" or "no-active")
                && terminalRefreshException is null
                && captureRefreshTerminalBoundary);
    }

    private bool IsRefreshPublicationOwnerCurrent(
        string expectedSessionId,
        long refreshGeneration,
        RuntimeEventConnectionOwnership? connectionOwnership)
    {
        if (!string.Equals(SessionId, expectedSessionId, StringComparison.Ordinal)
            || _refreshGeneration != refreshGeneration)
        {
            return false;
        }

        return connectionOwnership is not { } ownership
            || IsCurrentEventConnectionOwnership(expectedSessionId, ownership);
    }

    private Task PublishRefreshResultAsync(
        RuntimeRefreshResult result,
        CancellationToken cancellationToken)
    {
        if (result.ChangeKind != OpenCodeSessionChangeKind.None)
        {
            PublishCommittedProjectionChange(
                result.ChangeKind,
                result.ConnectionOwnership,
                result.PublicationSessionId);
        }

        QueueRuntimeTerminalBoundaryCapture(
            result.CaptureTerminalBoundary,
            result.ConnectionOwnership is null ? null : result.PublicationSessionId,
            result.ConnectionOwnership,
            cancellationToken);
        return Task.CompletedTask;
    }

    private bool ApplyChildSessionReferencesLoadResult(
        ChildSessionReferencesLoadResult childrenResult)
    {
        if (childrenResult.SessionCatalogRouteState is { } sessionCatalogRouteState)
        {
            SetRouteState(RuntimeRoute.SessionCatalog, sessionCatalogRouteState);
        }

        if (childrenResult.ChildSessionsRouteState is { } childSessionRouteState)
        {
            SetRouteState(RuntimeRoute.ChildSessions, childSessionRouteState);
        }

        _routeChildSessionReferences = childrenResult.References;
        Capabilities = Capabilities with
        {
            ChildSessions = MergeVisibleChildSessionReferences(
                _routeChildSessionReferences,
                ExtractChildSessionReferences(GetVisibleLiveMessages(_liveMessages), SessionId)),
        };
        RebuildCombinedState();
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
        return childrenResult.StartCatalogSubscription;
    }

    private void ApplyStatus(
        UpstreamSessionStatus status,
        out OpenCodeMessage? terminalPromptMessageToPersist,
        out bool captureTerminalBoundary,
        string? expectedEventSessionId = null,
        RuntimeEventConnectionOwnership? connectionOwnership = null,
        string? interruptedRequiredPromptMessageId = null)
    {
        terminalPromptMessageToPersist = null;
        captureTerminalBoundary = false;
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
                    ApplyLiveTranscriptMutationReducers();
                    captureTerminalBoundary = terminalPromptMessageToPersist is not null
                        || captureTerminalBoundary;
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
        var stateReason = "ready";
        var pendingApproval = PendingApproval is not null;
        var pendingQuestion = PendingQuestion is not null;
        var activeTool = ToolActivities.Any(activity => activity.Status is OpenCodeToolStatus.Pending or OpenCodeToolStatus.Running);
        var submitHandoff = HasPendingSubmittedPromptSubmitHandoff();
        var unfinishedTurn = HasUnfinishedLatestUserTurn();
        var cancellingUpstreamBusy = State == OpenCodeSessionState.Cancelling && _upstreamBusy;
        var retryAttempt = _retryAttempt;
        var retry = retryAttempt.HasValue;

        if (pendingApproval || pendingQuestion)
        {
            nextState = OpenCodeSessionState.WaitingForApproval;
            statusText = pendingApproval ? "Waiting for approval" : "Waiting for input";
            stateReason = pendingApproval ? "pending-approval" : "pending-question";
        }
        else if (retry)
        {
            nextState = OpenCodeSessionState.Running;
            statusText = $"Retrying (attempt {retryAttempt.GetValueOrDefault()})";
            if (!string.IsNullOrWhiteSpace(_retryMessage))
                statusText += $": {NormalizeRuntimeOwnedErrorText(_retryMessage)}";
            stateReason = "retry";
        }
        else if (activeTool)
        {
            nextState = OpenCodeSessionState.WaitingForTool;
            statusText = "Using tools";
            stateReason = "active-tool";
        }
        else if (submitHandoff)
        {
            nextState = OpenCodeSessionState.Running;
            statusText = "Submitting prompt...";
            stateReason = "submit-handoff";
        }
        else if (unfinishedTurn)
        {
            nextState = OpenCodeSessionState.Running;
            statusText = ResolveLatestTurnActivityStatusText() ?? "Working";
            stateReason = "unfinished-turn";
        }
        else if (cancellingUpstreamBusy)
        {
            nextState = OpenCodeSessionState.Cancelling;
            statusText = "Cancelling...";
            stateReason = "cancelling-upstream-busy";
        }
        else if (_upstreamBusy)
        {
            nextState = OpenCodeSessionState.Running;
            statusText = ResolveLatestTurnActivityStatusText() ?? "Working";
            stateReason = "upstream-busy";
        }

        SetState(nextState, statusText);
    }

    private bool ShouldEvaluateIdleUnfinishedLatestUserTurnInterruption(UpstreamSessionStatus status)
    {
        return _classifyIdleUnfinishedLatestUserTurnAsInterrupted
            && string.Equals(status.Type, "idle", StringComparison.OrdinalIgnoreCase)
            && !_upstreamBusy
            && _activeSubmittedPromptTurn is null
            && !HasPendingSubmittedPromptSubmitHandoff();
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

    private static string NormalizeDiagnosticRefreshSource(string source)
    {
        return source switch
        {
            "submit" => "submit",
            "sse-event" => "sse-event",
            "event-baseline" => "event-baseline",
            "sse-child-operator-event" => "sse-child-operator-event",
            "sse-parent-child-event" => "sse-parent-child-event",
            "state-transition" => "state-transition",
            "manual-refresh" => "manual-refresh",
            "reconciliation" => "reconciliation",
            "queued-refresh" => "queued-refresh",
            _ => "unknown",
        };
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
        if (message.Metadata.Failure is not null)
        {
            return message.Metadata.CompletedAt is not null;
        }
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
               && message.Metadata.Failure is null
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
        ClearLiveMessageUpdateState(optimisticMessageId);
        ClearLiveMessageUpdateState(authoritativeMessageId);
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
            || string.IsNullOrWhiteSpace(_activePendingSubmittedPromptProvisionalMessageId))
        {
            return;
        }

        var staleOptimisticMessageId = _latestSubmittedPromptMessageId;
        var staleProvisionalMessageId = _activePendingSubmittedPromptProvisionalMessageId;
        ClearLiveMessageUpdateState(staleOptimisticMessageId);
        ClearLiveMessageUpdateState(staleProvisionalMessageId);
        _optimisticRollbackMessageIds.Remove(staleOptimisticMessageId);
        if (!string.Equals(staleOptimisticMessageId, staleProvisionalMessageId, StringComparison.Ordinal))
        {
            _retiredSubmittedPromptSourceMessageIds.Add(staleOptimisticMessageId);
        }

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

    private static List<string> GetLivePartIdsSnapshot(
        OpenCodeMessage message,
        IReadOnlyDictionary<string, List<string>> partIdsByMessageId)
    {
        return partIdsByMessageId.TryGetValue(message.Id, out var partIds)
            ? partIds.ToList()
            : Enumerable.Range(0, message.Parts.Count).Select(index => index.ToString(CultureInfo.InvariantCulture)).ToList();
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
        var routeCommit = await MutatePublicStateAsync(
            () =>
            {
                if (result.SessionCatalogRouteState is { } sessionCatalogRouteState)
                {
                    SetRouteState(RuntimeRoute.SessionCatalog, sessionCatalogRouteState);
                }

                if (result.ChildSessionsRouteState is { } childSessionRouteState)
                {
                    SetRouteState(RuntimeRoute.ChildSessions, childSessionRouteState);
                }
                return true;
            },
            cancellationToken).ConfigureAwait(false);
        NotifyChanged(routeCommit.ChangeKind);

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
        var routeCommit = await MutatePublicStateAsync(
            () =>
            {
                if (result.RouteState is { } routeState)
                {
                    SetRouteState(RuntimeRoute.TaskProgress, routeState);
                }
                return true;
            },
            cancellationToken).ConfigureAwait(false);
        NotifyChanged(routeCommit.ChangeKind);

        return result.Items;
    }

    private async Task ApplyDeferredCatalogSubscriptionAsync(bool shouldStart, CancellationToken cancellationToken)
    {
        if (shouldStart)
        {
            await StartCatalogGlobalEventSubscriptionIfNeededAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<OpenCodeSessionChangeKind?> TryApplyTodoUpdatedAsync(
        JsonElement properties,
        string expectedEventSessionId,
        RuntimeEventConnectionOwnership connectionOwnership,
        CancellationToken cancellationToken)
    {
        if (!TryGetTodoPayload(properties, out var payload))
        {
            return null;
        }

        var todoItems = ParseTodoItems(payload);
        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            EnsureCurrentEventConnectionOwnership(expectedEventSessionId, connectionOwnership);
            var before = BeginPublicStateCommitUnderLock();
            TodoItems = todoItems;
            SetRouteState(RuntimeRoute.TaskProgress, OpenCodeRuntimeRouteSupport.Supported);
            Capabilities = Capabilities with
            {
                SupportsTaskProgress = HasActiveSession && IsRouteSupported(_routeSupport.TaskProgress),
                TaskProgressRouteState = _routeSupport.TaskProgress,
                TodoItems = TodoItems,
            };
            return CompletePublicStateCommitUnderLock(before);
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
        string? targetSessionId = null)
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

        return new PendingApprovalLoadResult(activeRequest, requests.ToReadOnly());
    }

    private async Task<TranscriptMutationPublication> ReusePersistedAlwaysApprovalsAsync(
        long expectedOperatorStateRevision,
        bool suppressRoutedChildApprovalReuse,
        string expectedSessionId,
        long refreshGeneration,
        RuntimeEventConnectionOwnership? connectionOwnership,
        bool mutationLockAlreadyHeld,
        CancellationToken cancellationToken)
    {
        var changeKind = OpenCodeSessionChangeKind.None;
        var captureTerminalBoundary = false;
        var firstCandidate = true;
        while (true)
        {
            OpenCodeApprovalRequest? request;
            long candidateOperatorStateRevision;
            await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                if (!IsRefreshPublicationOwnerCurrent(expectedSessionId, refreshGeneration, connectionOwnership)
                    || (firstCandidate
                        && _operatorStateRevision != expectedOperatorStateRevision))
                {
                    return new TranscriptMutationPublication(changeKind, captureTerminalBoundary);
                }

                request = _livePendingApproval is { } direct
                          && IsInteractionVisible(direct.MessageId, direct.ToolCallId)
                    ? direct
                    : _livePendingQuestion is { } question
                      && IsInteractionVisible(question.MessageId, question.ToolCallId)
                        ? null
                    : suppressRoutedChildApprovalReuse
                        ? null
                        : RoutedPendingApproval;
                candidateOperatorStateRevision = _operatorStateRevision;
            }
            finally
            {
                _stateLock.Release();
            }

            firstCandidate = false;
            if (request is null)
            {
                return new TranscriptMutationPublication(changeKind, captureTerminalBoundary);
            }

            var reusedAdmission = await TryReusePersistedAlwaysApprovalAsync(
                request,
                candidateOperatorStateRevision,
                expectedSessionId,
                refreshGeneration,
                connectionOwnership,
                cancellationToken).ConfigureAwait(false);
            if (reusedAdmission is not { } admission)
            {
                return new TranscriptMutationPublication(changeKind, captureTerminalBoundary);
            }

            EnsureEventWriteResponseOwnership(admission);
            var refreshResult = await RefreshAllCoreAsync(
                OpenCodeSessionChangeKind.State
                    | OpenCodeSessionChangeKind.Approval
                    | OpenCodeSessionChangeKind.Question,
                cancellationToken,
                source: "permission-always-reuse",
                direct: true,
                routePlan: CreateInteractionResponseRefreshPlan(suppressRoutedChildApprovalReuse),
                mutationLockAlreadyHeld: mutationLockAlreadyHeld,
                refreshConnectionOwnership: connectionOwnership,
                reusePersistedAlwaysApprovals: false).ConfigureAwait(false);
            EnsureEventWriteResponseOwnership(admission);
            changeKind |= refreshResult.ChangeKind;
            captureTerminalBoundary |= refreshResult.CaptureTerminalBoundary;

            bool progressed;
            lock (_interactionResponseSync)
            {
                progressed = !_interactionRequestRevisions.ContainsKey(("permission", request.SessionId, request.RequestId));
            }
            if (!progressed)
            {
                return new TranscriptMutationPublication(changeKind, captureTerminalBoundary);
            }
        }
    }

    private async Task<RuntimeEventWriteAdmission?> TryReusePersistedAlwaysApprovalAsync(
        OpenCodeApprovalRequest request,
        long? expectedOperatorStateRevision,
        string expectedSessionId,
        long refreshGeneration,
        RuntimeEventConnectionOwnership? connectionOwnership,
        CancellationToken cancellationToken)
    {
        if (!IsSafePendingApprovalForReuse(request)
            || !IsCurrentOperatorStateRevision(expectedOperatorStateRevision)
            || !IsRefreshPublicationOwnerCurrent(expectedSessionId, refreshGeneration, connectionOwnership))
        {
            return null;
        }

        var records = await LoadApprovalHistoryRecordsAsync(request.SessionId, cancellationToken).ConfigureAwait(false);
        if (!IsRefreshPublicationOwnerCurrent(expectedSessionId, refreshGeneration, connectionOwnership))
        {
            return null;
        }
        var matchingGrant = records.LastOrDefault(record => IsReusableAlwaysApprovalGrant(record, request));
        if (matchingGrant is null)
        {
            return null;
        }

        if (!IsCurrentOperatorStateRevision(expectedOperatorStateRevision)
            || !IsRefreshPublicationOwnerCurrent(expectedSessionId, refreshGeneration, connectionOwnership)
            || !IsStillSafePendingApprovalForReuse(request))
        {
            return null;
        }

        var reusedDecision = new OpenCodeApprovalDecision(
            request.RequestId,
            OpenCodeApprovalReply.Always,
            $"Automatically reused matching session grant from {matchingGrant.RequestId}");
        var writeAdmission = connectionOwnership is { } expectedOwnership
            ? CaptureEventWriteAdmission(expectedSessionId, expectedOwnership)
            : CaptureCurrentEventWriteAdmission(expectedSessionId);
        InteractionResponseKey? responseClaim = null;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            responseClaim = await ClaimInteractionResponseAsync(
                "permission",
                request.SessionId,
                request.RequestId,
                cancellationToken,
                requirePending: false,
                expectedEventSessionId: connectionOwnership is null ? null : expectedSessionId,
                connectionOwnership: connectionOwnership,
                expectedOperatorStateRevision: expectedOperatorStateRevision).ConfigureAwait(false);
            if (!IsRefreshPublicationOwnerCurrent(expectedSessionId, refreshGeneration, connectionOwnership))
            {
                throw new OperationCanceledException("The persisted approval response claim belongs to a retired refresh owner.");
            }
            await SendAsync(HttpMethod.Post, $"/permission/{request.RequestId}/reply", new
            {
                reply = MapApprovalReplyToSidecarReply(OpenCodeApprovalReply.Always),
                message = string.Empty,
            }, writeAdmission, cancellationToken).ConfigureAwait(false);
            EnsureEventWriteResponseOwnership(writeAdmission);
            if (!IsRefreshPublicationOwnerCurrent(expectedSessionId, refreshGeneration, connectionOwnership))
            {
                throw new OperationCanceledException("The persisted approval response belongs to a retired refresh owner.");
            }
        }
        catch (OperationCanceledException)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                throw;
            }

            EnsureEventWriteResponseOwnership(writeAdmission);
            var resolved = false;
            if (responseClaim is { } claim
                && await ReconcileCancelledInteractionResponseAsync(claim, writeAdmission).ConfigureAwait(false)
                && IsRefreshPublicationOwnerCurrent(expectedSessionId, refreshGeneration, connectionOwnership))
            {
                EnsureEventWriteResponseOwnership(writeAdmission);
                await RecordApprovalDecisionAsync(
                    request,
                    reusedDecision,
                    CancellationToken.None,
                    writeAdmission).ConfigureAwait(false);
                resolved = IsRefreshPublicationOwnerCurrent(expectedSessionId, refreshGeneration, connectionOwnership);
            }

            EnsureEventWriteResponseOwnership(writeAdmission);
            return resolved ? writeAdmission : null;
        }
        catch
        {
            EnsureEventWriteResponseOwnership(writeAdmission);
            if (responseClaim is { } claim
                && await ReconcileCancelledInteractionResponseAsync(claim, writeAdmission).ConfigureAwait(false)
                && _terminalRuntimeFailure is null
                && IsRefreshPublicationOwnerCurrent(expectedSessionId, refreshGeneration, connectionOwnership))
            {
                EnsureEventWriteResponseOwnership(writeAdmission);
                await RecordApprovalDecisionAsync(
                    request,
                    reusedDecision,
                    CancellationToken.None,
                    writeAdmission).ConfigureAwait(false);
                EnsureEventWriteResponseOwnership(writeAdmission);
                return IsRefreshPublicationOwnerCurrent(expectedSessionId, refreshGeneration, connectionOwnership)
                    ? writeAdmission
                    : null;
            }

            EnsureEventWriteResponseOwnership(writeAdmission);
            return null;
        }

        await RecordApprovalDecisionAsync(
            request,
            reusedDecision,
            cancellationToken,
            writeAdmission).ConfigureAwait(false);
        EnsureEventWriteResponseOwnership(writeAdmission);
        return IsRefreshPublicationOwnerCurrent(expectedSessionId, refreshGeneration, connectionOwnership)
            ? writeAdmission
            : null;
    }

    private bool IsCurrentOperatorStateRevision(long? expectedOperatorStateRevision)
    {
        return expectedOperatorStateRevision is null
            || Volatile.Read(ref _operatorStateRevision) == expectedOperatorStateRevision.Value;
    }

    private bool IsStillSafePendingApprovalForReuse(OpenCodeApprovalRequest request)
    {
        return string.Equals(request.SessionId, SessionId, StringComparison.Ordinal)
               && IsInteractionVisible(request.MessageId, request.ToolCallId)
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
            SessionCatalogRouteState = _routeSupport.SessionCatalog,
            ProviderCatalogRouteState = bootstrapFacts.ProviderRouteState,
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
            provider.DefaultModel,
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
                : await SendAndReadOptionalDocumentAsync(
                    httpClient,
                    HttpMethod.Get,
                    "/provider",
                    null,
                    credentials,
                    writeAdmission: null,
                    dispatchReceipt: null,
                    cancellationToken: cancellationToken).ConfigureAwait(false);
            if (document is null)
            {
                return ProviderBootstrapResult.Unsupported;
            }

            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                RecordBootstrapDiagnostic("provider", "unknown", $"The {(selectedSidecarRoute ? "/provider/runtime" : "/provider")} route returned a non-object JSON payload.");
                return ProviderBootstrapResult.Unknown;
            }

            IReadOnlyList<OpenCodeModelOption> models;
            OpenCodeModelSelection? defaultModel;
            if (selectedSidecarRoute)
            {
                models = ParseSelectedSidecarProviderModels(document.RootElement, out defaultModel);
            }
            else
            {
                models = ParseProviderModels(document.RootElement, out var providerDefaults);
                defaultModel = ResolveDefaultModel(models, providerDefaults);
            }

            return new ProviderBootstrapResult(OpenCodeRuntimeRouteSupport.Supported, models, defaultModel);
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
            using var document = await SendAndReadOptionalDocumentAsync(
                httpClient,
                HttpMethod.Get,
                "/agent",
                null,
                credentials,
                writeAdmission: null,
                dispatchReceipt: null,
                cancellationToken: cancellationToken).ConfigureAwait(false);
            if (document is null)
            {
                return AgentBootstrapResult.Unsupported;
            }

            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                RecordBootstrapDiagnostic("agent", "unknown", "The /agent route returned a non-array JSON payload.");
                return AgentBootstrapResult.Unknown;
            }

            IReadOnlyList<OpenCodeAgentOption> agents = document.RootElement.EnumerateArray()
                .Select(ParseAgentOption)
                .OfType<OpenCodeAgentOption>()
                .ToArray();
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
            using var document = await SendAndReadOptionalDocumentAsync(
                httpClient,
                HttpMethod.Get,
                "/command",
                null,
                credentials,
                writeAdmission: null,
                dispatchReceipt: null,
                cancellationToken: cancellationToken).ConfigureAwait(false);
            if (document is null)
            {
                return CommandBootstrapResult.Unsupported;
            }

            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                RecordBootstrapDiagnostic("command", "unknown", "The /command route returned a non-array JSON payload.");
                return CommandBootstrapResult.Unknown;
            }

            IReadOnlyList<OpenCodeCommandOption> commands = document.RootElement.EnumerateArray()
                .Select(ParseCommandOption)
                .OfType<OpenCodeCommandOption>()
                .ToArray();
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
        out OpenCodeModelSelection? defaultModel)
    {
        EnsureOnlyCompactProviderProperties(root, "root", "all", "connected", "default");
        if (!root.TryGetProperty("all", out var providers) || providers.ValueKind != JsonValueKind.Array
            || !root.TryGetProperty("connected", out var connected) || connected.ValueKind != JsonValueKind.Array
            || !root.TryGetProperty("default", out var defaultValue)
            || defaultValue.ValueKind is not (JsonValueKind.Object or JsonValueKind.Null))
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

        OpenCodeModelSelection? parsedDefault = null;
        if (defaultValue.ValueKind == JsonValueKind.Object)
        {
            EnsureOnlyCompactProviderProperties(defaultValue, "default model", "providerID", "modelID");
            parsedDefault = new OpenCodeModelSelection(
                ReadRequiredCompactIdentity(defaultValue, "providerID", "default provider ID"),
                ReadRequiredCompactIdentity(defaultValue, "modelID", "default model ID"));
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
                long? contextWindowTokens = null;
                if (limit.TryGetProperty("context", out var context))
                {
                    if (context.ValueKind != JsonValueKind.Number
                        || !context.TryGetInt64(out var parsedContextWindowTokens)
                        || parsedContextWindowTokens <= 0)
                    {
                        throw new InvalidOperationException("The /provider/runtime route returned an incompatible context limit.");
                    }

                    contextWindowTokens = parsedContextWindowTokens;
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
            || parsedDefault is not null
            && (!providerModelIds.TryGetValue(parsedDefault.ProviderId, out var defaultModelIds)
                || !defaultModelIds.Contains(parsedDefault.ModelId)))
        {
            throw new InvalidOperationException("The /provider/runtime route returned inconsistent connected-provider facts.");
        }

        defaultModel = parsedDefault;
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
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
        {
            if (!allowed.Contains(property.Name, StringComparer.Ordinal) || !seen.Add(property.Name))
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
                SessionCatalogRouteState = _routeSupport.SessionCatalog,
                ProviderCatalogRouteState = _routeSupport.ProviderList,
            };
        }

        return capabilities with
        {
            SupportsChildSessions = true,
            SupportsCompactionRecall = IsRouteSupported(_routeSupport.CompactionRecall),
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
            SessionCatalogRouteState = _routeSupport.SessionCatalog,
            ProviderCatalogRouteState = _routeSupport.ProviderList,
            TodoItems = TodoItems,
        };
    }

    private async Task ApplyReturnedMessageAsync(
        JsonElement element,
        string expectedSessionId,
        RuntimeEventConnectionOwnership connectionOwnership,
        RuntimeEventWriteAdmission writeAdmission,
        CancellationToken cancellationToken)
    {
        EnsureEventWriteResponseOwnership(writeAdmission);
        ParsedMessage parsed;
        try
        {
            parsed = ParseMessageWithPartIds(element, expectedSessionId);
        }
        catch
        {
            EnsureEventWriteResponseOwnership(writeAdmission);
            throw;
        }

        var changeKind = OpenCodeSessionChangeKind.None;
        var captureTerminalBoundary = false;
        await _eventApplicationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            EnsureEventWriteResponseOwnership(writeAdmission);
            EnsureCurrentEventConnectionOwnership(expectedSessionId, connectionOwnership);
            await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                EnsureEventWriteResponseOwnership(writeAdmission);
                EnsureCurrentEventConnectionOwnership(expectedSessionId, connectionOwnership);
                EnsureInitialized();
                var before = BeginPublicStateCommitUnderLock();
                var candidateMessages = UpsertLiveMessage(_liveMessages, parsed.Message);

                _liveMessages = candidateMessages;
                _livePartIdsByMessageId[parsed.Message.Id] = parsed.PartIds.ToList();
                ClearLiveMessageRemovalTombstone(parsed.Message.Id);
                MarkLiveMessageUpdated(parsed.Message.Id);
                foreach (var partId in parsed.PartIds)
                {
                    MarkLivePartUpdated(parsed.Message.Id, partId);
                }
                SetRouteState(RuntimeRoute.VisibleContextHistory, OpenCodeRuntimeRouteSupport.Supported);
                var mutationPublication = ApplyLiveTranscriptMutation(expectedSessionId, connectionOwnership);
                changeKind |= mutationPublication.ChangeKind;
                captureTerminalBoundary |= mutationPublication.CaptureTerminalBoundary;
                changeKind |= CompletePublicStateCommitUnderLock(before);
            }
            finally
            {
                _stateLock.Release();
            }

            EnsureCommittedChangeOwnership(writeAdmission);
            PublishCommittedProjectionChange(changeKind, connectionOwnership, expectedSessionId);
        }
        finally
        {
            _eventApplicationLock.Release();
        }

        QueueRuntimeTerminalBoundaryCapture(
            captureTerminalBoundary,
            expectedSessionId,
            connectionOwnership,
            eventCancellationToken: cancellationToken);
    }

    private async Task ApplyVisibleContextRouteStateAsync(
        OpenCodeRuntimeRouteSupport state,
        string expectedSessionId,
        RuntimeEventConnectionOwnership connectionOwnership,
        RuntimeEventWriteAdmission writeAdmission,
        CancellationToken cancellationToken)
    {
        await _eventApplicationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            EnsureEventWriteResponseOwnership(writeAdmission);
            EnsureCurrentEventConnectionOwnership(expectedSessionId, connectionOwnership);
            await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            var changeKind = OpenCodeSessionChangeKind.None;
            try
            {
                EnsureEventWriteResponseOwnership(writeAdmission);
                EnsureCurrentEventConnectionOwnership(expectedSessionId, connectionOwnership);
                var before = BeginPublicStateCommitUnderLock();
                SetRouteState(RuntimeRoute.VisibleContextHistory, state);
                changeKind = CompletePublicStateCommitUnderLock(before);
            }
            finally
            {
                _stateLock.Release();
            }

            EnsureCommittedChangeOwnership(writeAdmission);
            PublishCommittedProjectionChange(changeKind, connectionOwnership, expectedSessionId);
        }
        finally
        {
            _eventApplicationLock.Release();
        }
    }

    private void MarkStagedContextRouteSupported()
    {
        SetRouteState(RuntimeRoute.StagedContext, OpenCodeRuntimeRouteSupport.Supported);
    }

    private void MarkStagedContextRouteUnsupported()
    {
        SetRouteState(RuntimeRoute.StagedContext, OpenCodeRuntimeRouteSupport.Unsupported);
    }

    private void MarkCompactionRecallRouteSupported()
    {
        SetRouteState(RuntimeRoute.CompactionRecall, OpenCodeRuntimeRouteSupport.Supported);
    }

    private void MarkCompactionRecallRouteUnsupported()
    {
        SetRouteState(RuntimeRoute.CompactionRecall, OpenCodeRuntimeRouteSupport.Unsupported);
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

    private void SetRouteState(RuntimeRoute route, OpenCodeRuntimeRouteSupport state)
    {
        if (!_routeSupport.Set(route, state))
        {
            return;
        }

        Capabilities = ApplySessionScopedCapabilities(Capabilities);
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

    private IReadOnlyList<OpenCodeRuntimeActionOption> CreateRuntimeActionOptions(IReadOnlyList<OpenCodeMessage> messages)
    {
        var sourceMessageIds = GetVisibleUserMessages(messages)
            .Select(static message => message.Id)
            .ToArray();
        var hasUserMessages = sourceMessageIds.Length > 0;
        var needsUserMessage = hasUserMessages ? null : "A prior user message is required for this session action.";
        var needsRevert = string.IsNullOrWhiteSpace(_revertMessageId) ? "There is no reverted message to restore." : null;
        var actions = new List<OpenCodeRuntimeActionOption>
        {
            new(OpenCodeRuntimeActionKind.Compact, "Compact") { DisabledReason = needsUserMessage },
            new(OpenCodeRuntimeActionKind.Undo, "Undo") { DisabledReason = needsUserMessage, SupportedSourceMessageIds = sourceMessageIds },
            new(OpenCodeRuntimeActionKind.Redo, "Redo") { DisabledReason = needsRevert },
            new(OpenCodeRuntimeActionKind.Fork, "Fork") { DisabledReason = needsUserMessage, SupportedSourceMessageIds = sourceMessageIds },
        };

        // The selected sidecar discontinued sharing; its remaining unshare route only clears a local link.
        // External endpoints retain their existing optional action contract.
        if (_serverLease is null)
        {
            actions.Add(new(OpenCodeRuntimeActionKind.Share, "Share", RequiresHostPolicy: true) { ShareUri = _shareUri });
            actions.Add(new(OpenCodeRuntimeActionKind.Unshare, "Unshare", RequiresHostPolicy: true)
            {
                DisabledReason = _shareUri is null ? "The active session is not shared." : null,
                ShareUri = _shareUri,
            });
        }

        return actions;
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
        var current = GetCurrentSeamMessages(messages);
        if (string.IsNullOrWhiteSpace(_revertMessageId))
        {
            // No visibility transformation: retain the Runtime-owned publication
            // instead of copying every body reference for each state commit.
            return current;
        }
        return OpenCodeTranscriptSemanticClassifier.ApplyVisibility(
            current,
            _livePartIdsByMessageId,
            _revertMessageId,
            _revertPartId);
    }

    private bool IsInteractionVisible(string? messageId, string? toolCallId)
    {
        if (string.IsNullOrWhiteSpace(_revertMessageId))
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(messageId))
        {
            return false;
        }

        var message = GetVisibleLiveMessages(_liveMessages)
            .FirstOrDefault(candidate => string.Equals(candidate.Id, messageId, StringComparison.Ordinal));
        if (message is null || string.IsNullOrWhiteSpace(toolCallId))
        {
            return message is not null;
        }

        return message.Parts
            .OfType<OpenCodeToolMessagePart>()
            .Any(part => string.Equals(part.CallId, toolCallId, StringComparison.Ordinal));
    }

    private IReadOnlyList<OpenCodeSessionReference> MergeVisibleChildSessionReferences(
        IReadOnlyList<OpenCodeSessionReference> existing,
        IReadOnlyList<OpenCodeSessionReference> visibleDiscovered)
    {
        if (string.IsNullOrWhiteSpace(_revertMessageId))
        {
            return MergeChildSessionReferences(existing, visibleDiscovered);
        }

        var visibleSessionIds = visibleDiscovered
            .Select(static reference => reference.SessionId)
            .Where(static sessionId => !string.IsNullOrWhiteSpace(sessionId))
            .ToHashSet(StringComparer.Ordinal);
        return MergeChildSessionReferences(
            existing.Where(reference => visibleSessionIds.Contains(reference.SessionId)).ToArray(),
            visibleDiscovered);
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
        OpenCodeModelSelection? DefaultModel)
    {
        public static ProviderBootstrapResult Unsupported { get; } = new(
            OpenCodeRuntimeRouteSupport.Unsupported,
            Array.Empty<OpenCodeModelOption>(),
            null);

        public static ProviderBootstrapResult Unknown { get; } = new(
            OpenCodeRuntimeRouteSupport.Unknown,
            Array.Empty<OpenCodeModelOption>(),
            null);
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
        for (var messageIndex = 0; messageIndex < messagesSnapshot.Count; messageIndex++)
        {
            var message = messagesSnapshot[messageIndex];
            for (var partIndex = 0; partIndex < message.Parts.Count; partIndex++)
            {
                if (message.Parts[partIndex] is OpenCodeToolMessagePart toolPart
                    && TryExtractTaskToolChildLifecycle(message, toolPart, parentSessionId, out var lifecycle))
                {
                    lifecycle = EnrichChildTaskLifecycleFromChildSession(lifecycle, childSessionEnrichmentById);
                    AddChildTaskLifecycleCandidate(candidatesByTaskCall, lifecycle, replaceExistingChildCandidate: true);
                }
            }
        }

        if (childSessions is { Count: > 0 })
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
        var candidates = new List<KeyValuePair<OpenCodeSessionBoundTaskKey, TaskToolPartReference>>();
        for (var messageIndex = 0; messageIndex < messages.Count; messageIndex++)
        {
            var message = messages[messageIndex];
            if (string.IsNullOrWhiteSpace(message.Id)) continue;
            for (var partIndex = 0; partIndex < message.Parts.Count; partIndex++)
            {
                if (message.Parts[partIndex] is OpenCodeToolMessagePart toolPart
                    && IsTaskToolPart(toolPart) && !string.IsNullOrWhiteSpace(toolPart.CallId))
                {
                    candidates.Add(new(
                        new OpenCodeSessionBoundTaskKey(parentSessionId, message.Id.Trim(), toolPart.CallId.Trim()),
                        new TaskToolPartReference(message, toolPart)));
                }
            }
        }
        return candidates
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

    private static OpenCodeModelSelection? ResolveDefaultModel(
        IReadOnlyList<OpenCodeModelOption> models,
        OpenCodeModelSelection? defaultModel)
    {
        var selected = defaultModel is null
            ? null
            : models.FirstOrDefault(model => IsSameModel(model, defaultModel));
        selected ??= models.FirstOrDefault();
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
            ChildSessions = HasActiveSession ? MergeVisibleChildSessionReferences(_routeChildSessionReferences, visibleChildSessions) : Array.Empty<OpenCodeSessionReference>(),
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
            SessionCatalogRouteState = _routeSupport.SessionCatalog,
            ProviderCatalogRouteState = _routeSupport.ProviderList,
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
            ResolveDefaultModel(capabilities.AvailableModels, _runtimeBootstrapFacts.DefaultModel),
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

    private void RebuildCombinedState(bool activeSessionDeleted = false)
    {
        var visibleLiveMessages = GetVisibleLiveMessages(_liveMessages);
        var failedPromptIds = visibleLiveMessages.Where(static message => message.Metadata.Failure is not null)
            .Select(static message => message.Metadata.ParentMessageId).OfType<string>().ToHashSet(StringComparer.Ordinal);
        _localPresentationMessages = _localPresentationMessages.Where(message =>
            !TryGetRuntimeTerminalPromptMessageId(message, out var promptId) || !failedPromptIds.Contains(promptId)).ToArray();
        var visibleMessages = _localPresentationMessages.Count == 0
            ? visibleLiveMessages
            : visibleLiveMessages.Concat(_localPresentationMessages).ToReadOnly();
        var combinedMessages = visibleMessages.Count == 0
            ? Array.Empty<OpenCodeMessage>()
            : NormalizeRetryMessageActions(new ReadOnlyCollection<OpenCodeMessage>(visibleMessages.ToList()));
        Messages = activeSessionDeleted
            ? combinedMessages
                .Select(static message => message with { AvailableActions = OpenCodeMessageActionAvailability.None })
                .ToReadOnly()
            : combinedMessages;
        var pendingApproval = _restoredPendingApproval ?? _livePendingApproval;
        var pendingQuestion = _restoredPendingQuestion ?? _livePendingQuestion;
        PendingApproval = pendingApproval is not null
            && IsInteractionVisible(pendingApproval.MessageId, pendingApproval.ToolCallId)
                ? pendingApproval
                : null;
        PendingQuestion = pendingQuestion is not null
            && IsInteractionVisible(pendingQuestion.MessageId, pendingQuestion.ToolCallId)
                ? pendingQuestion
                : null;
        ToolActivities = activeSessionDeleted
            ? Array.Empty<OpenCodeToolActivity>()
            : ExtractToolActivities(Messages);
        ReconcileChildTaskAcquisitionQueue();
        RefreshRoutedChildPendingInteractionOrder();
        _ = RebuildChildTaskActivitySummaries();
    }

    private void ClearActiveSessionState()
    {
        CancelGlobalConnectionBaselineOwner();
        RetireTranscriptAcquisitionsForSessionChange();
        RetireTranscriptPresentationForSessionChange();
        CancelAllChildTaskAcquisition();
        _childTaskParentGeneration++;
        _refreshGeneration++;
        SessionId = string.Empty;
        TranscriptBaseline = OpenCodeTranscriptBaseline.Empty;
        _residentCompactionRegions = Array.Empty<OpenCodeCompactionRegionDescriptor>();
        _compactionRegionEndCursorsByMarkerId.Clear();
        SelectedCompactionRegion = OpenCodeCompactionRegionBody.Empty;
        Title = null;
        LastError = null;
        _shareUri = null;
        _revertMessageId = null;
        _revertPartId = null;
        _revertMessagePosition = null;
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
        _liveMessageUpdateRevisions.Clear();
        _livePartUpdateRevisionsByMessageId.Clear();
        _liveTextDeltaAccumulators.Clear();
        _optimisticRollbackMessageIds.Clear();
        _activePendingSubmittedPromptPreexistingMessageIds.Clear();
        _retiredSubmittedPromptSourceMessageIds.Clear();
        _activeSubmittedPromptTurn = null;
        ClearActivePendingSubmittedPromptProvisionalAlias();
        _removedLiveMessageRevisions.Clear();
        PublishPhysicalRetirementSnapshot();
        _removedLivePartRevisionsByMessageId.Clear();
        _knownExistingReplaySourceMessageIds.Clear();
        _lastOptimisticMessageCreatedAtUtc = DateTimeOffset.MinValue;
        _livePendingApproval = null;
        _livePendingQuestion = null;
        _routeChildSessionReferences = Array.Empty<OpenCodeSessionReference>();
        lock (_interactionResponseSync)
        {
            _attemptedInteractionResponses.Clear();
            _interactionRequestRevisions.Clear();
        }
        ClearChildTaskActivitySummaries();
        _restoredPendingApproval = null;
        _restoredPendingQuestion = null;
        _lastRecoverableSnapshot = null;
        _lastAutosaveFingerprint = null;
        TodoItems = Array.Empty<OpenCodeTodoItem>();
        ClearTrackedStagedContexts();
        ClearVerifiedCompletedTaskReceipts();
        ClearRoutedChildPendingState();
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

    private sealed class PendingChildTaskActivityState(
        string expectedEventSessionId,
        RuntimeEventConnectionOwnership connectionOwnership)
    {
        public string ExpectedEventSessionId { get; } = expectedEventSessionId;

        public RuntimeEventConnectionOwnership ConnectionOwnership { get; } = connectionOwnership;

        public ChildTaskObservedActivityState ObservedActivity { get; } = new();

        public Dictionary<string, ChildTaskMessageOwnership> MessageOwnership { get; } = new(StringComparer.Ordinal);

        public bool ConflictDetected { get; set; }

        public OpenCodeTaskActivitySummary? RetrySummary { get; set; }

        public long ObservedAtTimestamp { get; set; }
    }

    private sealed record PendingChildTaskActivityTimerRegistration(
        OpenCodeRuntimeSession Owner,
        long Generation,
        string ExpectedEventSessionId,
        RuntimeEventConnectionOwnership ConnectionOwnership);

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
            var message = ComparePhysicalPosition(
                left.MessageCreatedAt ?? DateTimeOffset.MaxValue,
                left.MessageId,
                right.MessageCreatedAt ?? DateTimeOffset.MaxValue,
                right.MessageId);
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

    private void NotifyChanged(
        OpenCodeSessionChangeKind kind,
        string? expectedEventSessionId = null,
        RuntimeEventConnectionOwnership? connectionOwnership = null)
    {
        if (kind == OpenCodeSessionChangeKind.None)
        {
            return;
        }

        var notificationSessionId = expectedEventSessionId;
        if (notificationSessionId is null && HasActiveSession)
        {
            notificationSessionId = SessionId;
        }

        var notification = connectionOwnership is { } ownership
            ? new ChangedObserverNotification(
                OpenCodeSessionChangeKind.None,
                null,
                kind,
                notificationSessionId,
                ownership)
            : new ChangedObserverNotification(
                kind,
                notificationSessionId,
                OpenCodeSessionChangeKind.None,
                null,
                null);
        lock (_notificationSuppressionSync)
        {
            if (_notificationSuppressionCount > 0)
            {
                _suppressedChangedNotification = _suppressedChangedNotification is { } suppressed
                    ? MergeChangedNotifications(suppressed, notification)
                    : notification;
                return;
            }
        }

        PublishChangedObservers(notification);
    }

    private IReadOnlyList<ChangedObserverReservation> NotifyChangedAndReserveAfterDequeue(
        OpenCodeSessionChangeKind kind,
        string expectedEventSessionId,
        RuntimeEventConnectionOwnership connectionOwnership)
    {
        var notification = new ChangedObserverNotification(
            OpenCodeSessionChangeKind.None,
            null,
            kind,
            expectedEventSessionId,
            connectionOwnership);
        lock (_notificationSuppressionSync)
        {
            if (_notificationSuppressionCount > 0)
            {
                _suppressedChangedNotification = _suppressedChangedNotification is { } suppressed
                    ? MergeChangedNotifications(suppressed, notification)
                    : notification;
                return Array.Empty<ChangedObserverReservation>();
            }
        }

        lock (_observerRegistrationSync)
        {
            var reservations = new List<ChangedObserverReservation>(_changedObservers.Count);
            foreach (var registration in _changedObservers)
            {
                var reservation = registration.Lane.PublishAndReserveAfterDequeue(notification);
                if (reservation is not null)
                {
                    reservations.Add(new ChangedObserverReservation(reservation));
                }
            }
            return reservations;
        }
    }

    private IReadOnlyList<ChangedObserverReservation> ReserveChangedObserversAfterPendingDequeue(
        string expectedEventSessionId,
        RuntimeEventConnectionOwnership connectionOwnership)
    {
        lock (_eventLoopSync)
        {
            if (!IsCurrentEventLoopSessionLocked(expectedEventSessionId, connectionOwnership.EventLoopGeneration))
            {
                throw new OperationCanceledException("The committed projection belongs to a retired Runtime session generation.");
            }

            lock (_globalConnectionBaselineSync)
            {
                if (_globalConnectionBaselineOwner is not { } owner
                    || !owner.Matches(expectedEventSessionId, connectionOwnership.EventLoopGeneration)
                    || owner.Cancellation.IsCancellationRequested)
                {
                    throw new OperationCanceledException("The committed projection publication owner retired before observer reservation.");
                }

                if (owner.InitialPublicationPending)
                {
                    return Array.Empty<ChangedObserverReservation>();
                }

                lock (_observerRegistrationSync)
                {
                    var reservations = new List<ChangedObserverReservation>(_changedObservers.Count);
                    foreach (var registration in _changedObservers)
                    {
                        var reservation = registration.Lane.ReserveAfterPendingDequeue();
                        if (reservation is not null)
                        {
                            reservations.Add(new ChangedObserverReservation(reservation));
                        }
                    }
                    return reservations;
                }
            }
        }
    }

    private IReadOnlyList<ChangedObserverReservation> PublishCommittedProjectionChangeAndReserveAfterDequeue(
        OpenCodeSessionChangeKind contribution,
        string expectedSessionId,
        RuntimeEventConnectionOwnership ownership)
    {
        if (contribution == OpenCodeSessionChangeKind.None)
        {
            return Array.Empty<ChangedObserverReservation>();
        }

        lock (_eventLoopSync)
        {
            if (!IsCurrentEventLoopSessionLocked(expectedSessionId, ownership.EventLoopGeneration))
            {
                throw new OperationCanceledException("The committed projection belongs to a retired Runtime session generation.");
            }

            lock (_globalConnectionBaselineSync)
            {
                if (_globalConnectionBaselineOwner is not { } owner
                    || !owner.Matches(expectedSessionId, ownership.EventLoopGeneration)
                    || owner.Cancellation.IsCancellationRequested)
                {
                    throw new OperationCanceledException("The committed projection publication owner retired before observer enqueue.");
                }

                if (owner.InitialPublicationPending)
                {
                    owner.InitialContribution |= contribution;
                    return Array.Empty<ChangedObserverReservation>();
                }

                return NotifyChangedAndReserveAfterDequeue(contribution, expectedSessionId, ownership);
            }
        }
    }

    private void PublishChangedAfterDequeue(
        IReadOnlyList<ChangedObserverReservation> reservations,
        OpenCodeSessionChangeKind kind,
        string expectedEventSessionId,
        RuntimeEventConnectionOwnership connectionOwnership)
    {
        var notification = new ChangedObserverNotification(
            OpenCodeSessionChangeKind.None,
            null,
            kind,
            expectedEventSessionId,
            connectionOwnership);
        foreach (var reservation in reservations)
        {
            _ = PublishChangedAfterDequeueAsync(reservation, notification);
        }
    }

    private async Task PublishChangedAfterDequeueAsync(
        ChangedObserverReservation reservation,
        ChangedObserverNotification notification)
    {
        try
        {
            await reservation.Reservation.Dequeued.ConfigureAwait(false);
            if (notification.Ownership is { } ownership
                && IsOwnedChangedContributionValid(notification.OwnedExpectedSessionId, ownership))
            {
                reservation.Reservation.Fulfill(notification);
            }
        }
        finally
        {
            reservation.Reservation.Release();
        }
    }

    private static void ReleaseChangedReservations(IReadOnlyList<ChangedObserverReservation>? reservations)
    {
        if (reservations is null)
        {
            return;
        }

        foreach (var reservation in reservations)
        {
            reservation.Reservation.Release();
        }
    }

    private static ChangedObserverNotification MergeChangedNotifications(
        ChangedObserverNotification pending,
        ChangedObserverNotification incoming)
    {
        var neutralKind = pending.NeutralKind;
        var neutralSessionId = pending.NeutralExpectedSessionId;
        if (incoming.NeutralKind != OpenCodeSessionChangeKind.None)
        {
            if (neutralKind == OpenCodeSessionChangeKind.None
                || string.Equals(neutralSessionId, incoming.NeutralExpectedSessionId, StringComparison.Ordinal))
            {
                neutralKind |= incoming.NeutralKind;
                neutralSessionId = incoming.NeutralExpectedSessionId;
            }
            else
            {
                neutralKind = incoming.NeutralKind;
                neutralSessionId = incoming.NeutralExpectedSessionId;
            }
        }

        var ownedKind = pending.OwnedKind;
        var ownedSessionId = pending.OwnedExpectedSessionId;
        var ownership = pending.Ownership;
        if (incoming.OwnedKind != OpenCodeSessionChangeKind.None
            && incoming.Ownership is { } incomingOwnership)
        {
            if (ownership is { } pendingOwnership
                && pendingOwnership.EventLoopGeneration == incomingOwnership.EventLoopGeneration
                && string.Equals(ownedSessionId, incoming.OwnedExpectedSessionId, StringComparison.Ordinal))
            {
                ownedKind |= incoming.OwnedKind;
                if (incomingOwnership.ConnectionEpoch > pendingOwnership.ConnectionEpoch)
                {
                    ownership = incomingOwnership;
                }
            }
            else if (ShouldReplaceOwnedChangedContribution(
                         ownedSessionId,
                         ownership,
                         incoming.OwnedExpectedSessionId,
                         incomingOwnership))
            {
                ownedKind = incoming.OwnedKind;
                ownedSessionId = incoming.OwnedExpectedSessionId;
                ownership = incomingOwnership;
            }
        }

        return new ChangedObserverNotification(
            neutralKind,
            neutralSessionId,
            ownedKind,
            ownedSessionId,
            ownership);
    }

    private static bool ShouldReplaceOwnedChangedContribution(
        string? pendingSessionId,
        RuntimeEventConnectionOwnership? pendingOwnership,
        string? incomingSessionId,
        RuntimeEventConnectionOwnership incomingOwnership)
    {
        if (pendingOwnership is null)
        {
            return true;
        }

        var generationComparison = incomingOwnership.EventLoopGeneration.CompareTo(
            pendingOwnership.Value.EventLoopGeneration);
        return generationComparison > 0
            || generationComparison == 0
            && (incomingOwnership.ConnectionEpoch > pendingOwnership.Value.ConnectionEpoch
                || incomingOwnership.ConnectionEpoch == pendingOwnership.Value.ConnectionEpoch
                && !string.Equals(pendingSessionId, incomingSessionId, StringComparison.Ordinal));
    }

    private bool IsNeutralChangedNotificationValid(string? expectedSessionId)
    {
        var sessionId = _disposed ? _frozenNotificationSessionId : HasActiveSession ? SessionId : null;
        return expectedSessionId is null
            ? sessionId is null
            : string.Equals(sessionId, expectedSessionId, StringComparison.Ordinal);
    }

    private bool IsOwnedChangedContributionValid(
        string? expectedSessionId,
        RuntimeEventConnectionOwnership ownership)
    {
        lock (_eventLoopSync)
        {
            var currentSessionId = _disposed ? _frozenNotificationSessionId : HasActiveSession ? SessionId : null;
            var generation = _disposed ? _frozenNotificationEventLoopGeneration : _eventLoopGeneration;
            return expectedSessionId is { } ownedSessionId
                && string.Equals(currentSessionId, ownedSessionId, StringComparison.Ordinal)
                && ownership.EventLoopGeneration == generation;
        }
    }

    private void DispatchChangedNotification(
        EventHandler<OpenCodeSessionChangedEventArgs> handler,
        ChangedObserverNotification notification)
    {
        var kind = IsNeutralChangedNotificationValid(notification.NeutralExpectedSessionId)
            ? notification.NeutralKind
            : OpenCodeSessionChangeKind.None;
        if (notification.Ownership is { } ownership
            && IsOwnedChangedContributionValid(
                notification.OwnedExpectedSessionId,
                ownership))
        {
            kind |= notification.OwnedKind;
        }
        if (kind != OpenCodeSessionChangeKind.None)
        {
            handler(this, new OpenCodeSessionChangedEventArgs(kind));
        }
    }

    private void BeginNotificationSuppression()
    {
        lock (_notificationSuppressionSync)
        {
            if (_notificationSuppressionCount == 0)
            {
                _suppressedChangedNotification = null;
            }

            _notificationSuppressionCount++;
        }
    }

    private void EndNotificationSuppression()
    {
        ChangedObserverNotification? pending = null;
        lock (_notificationSuppressionSync)
        {
            if (_notificationSuppressionCount <= 0)
            {
                throw new InvalidOperationException("Runtime notification suppression is unbalanced.");
            }

            _notificationSuppressionCount--;
            if (_notificationSuppressionCount == 0)
            {
                pending = _suppressedChangedNotification;
                _suppressedChangedNotification = null;
            }
        }

        if (pending is not null)
        {
            PublishChangedObservers(pending);
        }
    }

    private void PublishChangedObservers(ChangedObserverNotification notification)
    {
        lock (_observerRegistrationSync)
        {
            foreach (var registration in _changedObservers)
            {
                registration.Lane.Publish(notification);
            }
        }
    }

    private void PublishObservers<TArgs>(
        List<ObserverRegistration<TArgs>> registrations,
        TArgs args,
        string? expectedEventSessionId = null,
        RuntimeEventConnectionOwnership? connectionOwnership = null)
        where TArgs : EventArgs
    {
        lock (_observerRegistrationSync)
        {
            foreach (var registration in registrations)
            {
                registration.Lane.Publish(new RuntimeObserverNotification<TArgs>(
                    args,
                    expectedEventSessionId,
                    connectionOwnership,
                    DeliverAfterConnectionRetirement: false));
            }
        }
    }

    private void PublishObservers<TArgs>(
        List<ObserverRegistration<TArgs>> registrations,
        RuntimeObserverNotification<TArgs> notification)
        where TArgs : EventArgs
    {
        lock (_observerRegistrationSync)
        {
            foreach (var registration in registrations)
            {
                registration.Lane.Publish(notification);
            }
        }
    }

    private void RemoveChangedObserver(EventHandler<OpenCodeSessionChangedEventArgs>? handler)
    {
        if (handler is null)
        {
            return;
        }

        ChangedObserverRegistration? removed = null;
        lock (_observerRegistrationSync)
        {
            for (var index = _changedObservers.Count - 1; index >= 0; index--)
            {
                if (!Equals(_changedObservers[index].Handler, handler))
                {
                    continue;
                }

                removed = _changedObservers[index];
                _changedObservers.RemoveAt(index);
                break;
            }
        }

        removed?.Lane.Stop();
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

    private void CompleteObservers()
    {
        ChangedObserverRegistration[] changed;
        ObserverRegistration<OpenCodeSessionCatalogInvalidatedEventArgs>[] catalog;
        lock (_observerRegistrationSync)
        {
            _observerRegistrationClosed = true;
            changed = _changedObservers.ToArray();
            catalog = _catalogObservers.ToArray();
            _changedObservers.Clear();
            _catalogObservers.Clear();
        }

        foreach (var registration in changed)
        {
            registration.Lane.Complete();
        }

        foreach (var registration in catalog)
        {
            registration.Lane.Complete();
        }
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

    private Task<SessionMutationLease> EnterEventWriteMutationAsync(CancellationToken cancellationToken)
    {
        return EnterSessionMutationAsync(cancellationToken, captureActiveSessionWriteAdmission: true);
    }

    private async Task<SessionMutationLease> EnterSessionMutationAsync(
        CancellationToken cancellationToken,
        bool captureActiveSessionWriteAdmission = false)
    {
        ThrowIfTerminalBoundaryPending();
        using var linkedCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _mutationAdmissionCts.Token);
        await _sessionMutationLock.WaitAsync(linkedCancellation.Token).ConfigureAwait(false);
        try
        {
            ThrowIfDisposed();
            ThrowIfTerminalBoundaryPending();
            RuntimeEventWriteAdmission? writeAdmission = captureActiveSessionWriteAdmission && HasActiveSession
                ? CaptureCurrentEventWriteAdmission()
                : null;
            return new SessionMutationLease(
                this,
                _sessionMutationLock,
                Interlocked.Read(ref _terminalGeneration),
                writeAdmission);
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
        long terminalGeneration,
        RuntimeEventWriteAdmission? writeAdmission) : IDisposable
    {
        private SemaphoreSlim? _semaphore = semaphore;
        private RuntimeEventWriteAdmission? _writeAdmission = writeAdmission;

        public static SessionMutationLease Unowned() => new(null, null, 0, null);

        public RuntimeEventWriteAdmission CaptureEventWriteAdmission()
        {
            ThrowIfMutationOwnershipRetired();
            if (_writeAdmission is { } admission)
            {
                return admission;
            }

            if (owner is null)
            {
                throw new InvalidOperationException("An unowned session mutation cannot admit an event-connected write.");
            }

            var capturedAdmission = owner.CaptureCurrentEventWriteAdmission();
            _writeAdmission = capturedAdmission;
            return capturedAdmission;
        }

        public void ThrowIfMutationOwnershipRetired()
        {
            ThrowIfTerminalBoundaryCrossed();
            if (owner is not null)
            {
                owner.EnsureEventWriteResponseOwnership(_writeAdmission);
            }
        }

        public void ThrowIfTerminalBoundaryCrossed()
        {
            if (owner is not null
                && (Volatile.Read(ref owner._terminalBoundaryIntentCount) != 0
                    || terminalGeneration != Interlocked.Read(ref owner._terminalGeneration)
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

        public SubmittedPromptTurnState Clone()
        {
            var clone = new SubmittedPromptTurnState(
                Generation,
                PublicSubmittedMessageId,
                _slots.Select(static slot => slot.SubmittedPart).ToArray())
            {
                Accepted = Accepted,
                SubmitPending = SubmitPending,
            };
            clone._rawMessageIds.Clear();
            clone._rawMessageIds.UnionWith(_rawMessageIds);
            for (var index = 0; index < _slots.Count; index++)
            {
                clone._slots[index].RawPartId = _slots[index].RawPartId;
            }
            return clone;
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
        OpenCodeTranscriptBaseline? Baseline = null,
        IReadOnlySet<string>? ExistingReplaySourceMessageIds = null,
        IReadOnlyDictionary<string, long>? ReplaySourceAttemptStartRevisionsByMessageId = null,
        IReadOnlyList<OpenCodeCompactionRegionDescriptor>? ResidentCompactionRegions = null,
        IReadOnlyDictionary<string, string>? CompactionRegionEndCursorsByMarkerId = null,
        string? RevertMessageId = null,
        string? RevertPartId = null,
        TranscriptPhysicalPosition? RevertPosition = null,
        long? RevertPositionAttemptStartRevision = null,
        bool RevertCaptured = false,
        IReadOnlyDictionary<string, long>? AttemptStartRevisionsByMessageId = null,
        IReadOnlySet<string>? ResurrectedMessageIds = null,
        TranscriptConvergenceMutations? ConvergenceMutations = null);

    private sealed record TranscriptConvergenceMutations(
        IReadOnlySet<string> RemovedMessageIds,
        IReadOnlySet<(string MessageId, string PartId)> RemovedPartKeys,
        IReadOnlySet<string> ClearedMessageUpdateIds,
        IReadOnlySet<(string MessageId, string PartId)> ClearedDeltaAccumulatorKeys,
        IReadOnlySet<string> ResurrectedMessageIds,
        IReadOnlySet<(string MessageId, string PartId)> ResurrectedPartKeys,
        PromptConvergenceState? PromptState)
    {
        public static TranscriptConvergenceMutations Combine(
            TranscriptConvergenceMutations? first,
            TranscriptConvergenceMutations? second)
        {
            if (first is null)
            {
                return second ?? Empty;
            }
            if (second is null)
            {
                return first;
            }

            return new TranscriptConvergenceMutations(
                first.RemovedMessageIds.Concat(second.RemovedMessageIds).ToHashSet(StringComparer.Ordinal),
                first.RemovedPartKeys.Concat(second.RemovedPartKeys).ToHashSet(),
                first.ClearedMessageUpdateIds.Concat(second.ClearedMessageUpdateIds).ToHashSet(StringComparer.Ordinal),
                first.ClearedDeltaAccumulatorKeys.Concat(second.ClearedDeltaAccumulatorKeys).ToHashSet(),
                first.ResurrectedMessageIds.Concat(second.ResurrectedMessageIds).ToHashSet(StringComparer.Ordinal),
                first.ResurrectedPartKeys.Concat(second.ResurrectedPartKeys).ToHashSet(),
                second.PromptState ?? first.PromptState);
        }

        private static TranscriptConvergenceMutations Empty { get; } = new(
            new HashSet<string>(StringComparer.Ordinal),
            new HashSet<(string MessageId, string PartId)>(),
            new HashSet<string>(StringComparer.Ordinal),
            new HashSet<(string MessageId, string PartId)>(),
            new HashSet<string>(StringComparer.Ordinal),
            new HashSet<(string MessageId, string PartId)>(),
            null);
    }

    private sealed record PromptConvergenceState(
        SubmittedPromptTurnState? ActiveSubmittedPromptTurn,
        Dictionary<string, long> LiveMessageUpdateRevisions,
        Dictionary<string, Dictionary<string, long>> LivePartUpdateRevisionsByMessageId,
        Dictionary<(string MessageId, string PartId), LiveTextDeltaAccumulator> LiveTextDeltaAccumulators,
        HashSet<string> OptimisticRollbackMessageIds,
        HashSet<string> ActivePendingSubmittedPromptPreexistingMessageIds,
        HashSet<string> RetiredSubmittedPromptSourceMessageIds,
        string? ActivePendingSubmittedPromptProvisionalMessageId,
        Dictionary<int, string> ActivePendingSubmittedPromptProvisionalPartIdsByIndex,
        string? LatestSubmittedPromptMessageId,
        string? CancelledPromptMessageId)
    {
        public PromptConvergenceState Copy() => new(
            ActiveSubmittedPromptTurn?.Clone(),
            new Dictionary<string, long>(LiveMessageUpdateRevisions, StringComparer.Ordinal),
            LivePartUpdateRevisionsByMessageId.ToDictionary(
                static pair => pair.Key,
                static pair => new Dictionary<string, long>(pair.Value, StringComparer.Ordinal),
                StringComparer.Ordinal),
            new Dictionary<(string MessageId, string PartId), LiveTextDeltaAccumulator>(LiveTextDeltaAccumulators),
            new HashSet<string>(OptimisticRollbackMessageIds, StringComparer.Ordinal),
            new HashSet<string>(ActivePendingSubmittedPromptPreexistingMessageIds, StringComparer.Ordinal),
            new HashSet<string>(RetiredSubmittedPromptSourceMessageIds, StringComparer.Ordinal),
            ActivePendingSubmittedPromptProvisionalMessageId,
            new Dictionary<int, string>(ActivePendingSubmittedPromptProvisionalPartIdsByIndex),
            LatestSubmittedPromptMessageId,
            CancelledPromptMessageId);
    }

    private sealed record LiveTextDeltaAccumulator(string Base, string Value);

    private readonly record struct TranscriptMutationPublication(
        OpenCodeSessionChangeKind ChangeKind,
        bool CaptureTerminalBoundary);

    private readonly record struct TranscriptPhysicalPosition(DateTimeOffset CreatedAt, string MessageId);

    private sealed class TranscriptAcquisitionEventState
    {
        public TranscriptAcquisitionEventState(
            long generation,
            long ownerGeneration,
            TranscriptAcquisitionScope scope,
            long startRevision)
        {
            Generation = generation;
            OwnerGeneration = ownerGeneration;
            Scope = scope;
            StartRevision = startRevision;
        }

        public long Generation { get; }
        public long OwnerGeneration { get; }
        public TranscriptAcquisitionScope Scope { get; }
        public long StartRevision { get; }
        public HashSet<string> RetainedParents { get; } = new(StringComparer.Ordinal);
        public HashSet<string> ClearedParents { get; } = new(StringComparer.Ordinal);
        public HashSet<string> ExactMessageIds { get; } = new(StringComparer.Ordinal);
        public Dictionary<(string MessageId, string PartId), OrphanPartState> OrphanParts { get; } = [];
        public Dictionary<(string MessageId, string PartId), string> OrphanDeltas { get; } = [];
    }

    private sealed record OrphanPartState(JsonElement Element, long Revision);

    private sealed record TodoItemsLoadResult(
        IReadOnlyList<OpenCodeTodoItem> Items,
        OpenCodeRuntimeRouteSupport? RouteState);

    private sealed record EventOperatorAggregateStage(
        string SessionId,
        long RefreshGeneration,
        long OperatorRevision,
        RuntimeEventConnectionOwnership ConnectionOwnership,
        bool LoadApproval,
        PendingApprovalLoadResult? Approval,
        PendingQuestionLoadResult? Question);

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
        long? ConnectionEpoch = null,
        long? CatalogGeneration = null,
        long? RefreshGeneration = null);

    private readonly record struct RuntimeEventConnectionOwnership(long EventLoopGeneration, long ConnectionEpoch);

    private readonly record struct RuntimeEventWriteAdmission(
        string SessionId,
        RuntimeEventConnectionOwnership ConnectionOwnership);

    private sealed class GlobalConnectionBaselineOwner(
        string sessionId,
        long eventLoopGeneration,
        CancellationTokenSource cancellation)
    {
        public string SessionId { get; } = sessionId;

        public long EventLoopGeneration { get; } = eventLoopGeneration;

        public CancellationTokenSource Cancellation { get; } = cancellation;

        public OpenCodeSessionChangeKind InitialContribution { get; set; }

        public bool InitialPublicationPending { get; set; } = true;

        public bool InitialBaselineApplied { get; set; }

        public bool InitialBaselineCommitted { get; set; }

        public bool Matches(string candidateSessionId, long candidateGeneration) =>
            string.Equals(SessionId, candidateSessionId, StringComparison.Ordinal)
            && EventLoopGeneration == candidateGeneration;
    }

    private sealed class GlobalConnectionBaselineAcquisition(
        GlobalConnectionBaselineOwner owner,
        long connectionEpoch,
        CancellationTokenSource cancellation)
    {
        public GlobalConnectionBaselineOwner Owner { get; } = owner;

        public long ConnectionEpoch { get; } = connectionEpoch;

        public CancellationTokenSource Cancellation { get; } = cancellation;

        public Task Task { get; set; } = System.Threading.Tasks.Task.CompletedTask;
    }

    private sealed record ObserverRegistration<TArgs>(
        EventHandler<TArgs> Handler,
        BoundedSemanticObserverLane<RuntimeObserverNotification<TArgs>> Lane)
        where TArgs : EventArgs;

    private sealed record ChangedObserverRegistration(
        EventHandler<OpenCodeSessionChangedEventArgs> Handler,
        BoundedSemanticObserverLane<ChangedObserverNotification> Lane);

    private sealed record ChangedObserverReservation(
        BoundedSemanticObserverLane<ChangedObserverNotification>.AfterDequeueReservation Reservation);

    private sealed record ChangedObserverNotification(
        OpenCodeSessionChangeKind NeutralKind,
        string? NeutralExpectedSessionId,
        OpenCodeSessionChangeKind OwnedKind,
        string? OwnedExpectedSessionId,
        RuntimeEventConnectionOwnership? Ownership);

    private sealed record RuntimeObserverNotification<TArgs>(
        TArgs Args,
        string? ExpectedSessionId,
        RuntimeEventConnectionOwnership? Ownership,
        bool DeliverAfterConnectionRetirement)
        where TArgs : EventArgs;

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

    private sealed class StagedContextCoordinator
    {
        public string? SessionId { get; set; }
        public long LifetimeGeneration { get; set; }
        public long EvidenceSequence { get; set; }
        public long LastListEvidenceSequence { get; set; }
        public Dictionary<string, StagedContextMeasurement> Confirmed { get; } = new(StringComparer.Ordinal);
        public List<StagedOperationReceipt> Receipts { get; } = [];

        public void Clear()
        {
            SessionId = null;
            LifetimeGeneration = 0;
            EvidenceSequence = 0;
            LastListEvidenceSequence = 0;
            Confirmed.Clear();
            Receipts.Clear();
        }
    }

    private sealed class StagedOperationReceipt(
        StagedOperationKind kind,
        string sessionId,
        long lifetimeGeneration,
        long operationSequence,
        RuntimeEventConnectionOwnership connectionOwnership,
        string? promptMessageId,
        IReadOnlyDictionary<string, StagedContextMeasurement> captured,
        IReadOnlyDictionary<string, StagedContextMeasurement>? before,
        IReadOnlyDictionary<string, StagedContextMeasurement>? expected)
    {
        public StagedOperationKind Kind { get; } = kind;
        public string SessionId { get; } = sessionId;
        public long LifetimeGeneration { get; } = lifetimeGeneration;
        public long OperationSequence { get; } = operationSequence;
        public RuntimeEventConnectionOwnership ConnectionOwnership { get; } = connectionOwnership;
        public string? PromptMessageId { get; } = promptMessageId;
        public IReadOnlyDictionary<string, StagedContextMeasurement> Captured { get; } =
            new Dictionary<string, StagedContextMeasurement>(captured, StringComparer.Ordinal);
        public IReadOnlyDictionary<string, StagedContextMeasurement>? Before { get; } = before is null
            ? null
            : new Dictionary<string, StagedContextMeasurement>(before, StringComparer.Ordinal);
        public IReadOnlyDictionary<string, StagedContextMeasurement>? Expected { get; } = expected is null
            ? null
            : new Dictionary<string, StagedContextMeasurement>(expected, StringComparer.Ordinal);
        public StagedReceiptPhase Phase { get; set; } = StagedReceiptPhase.Dispatching;
        public bool Dispatched { get; private set; }
        public long? MessageEvidenceSequence { get; set; }
        public long? AssistantEvidenceSequence { get; set; }
        public long? BusyEvidenceSequence { get; set; }
        public string? AssistantCandidateId { get; set; }
        public bool EvidenceContradictory { get; set; }

        public void MarkDispatched()
        {
            Dispatched = true;
        }
    }

    private sealed class PromptAdmissionOutcomeUnknownException(string message, Exception innerException)
        : InvalidOperationException(message, innerException);

    private sealed class StagedMutationOutcomeUnknownException(string message, Exception? innerException = null)
        : InvalidOperationException(message, innerException);
}

internal static class ReadOnlyCollectionExtensions
{
    public static ReadOnlyCollection<T> ToReadOnly<T>(this IEnumerable<T> items)
    {
        return new ReadOnlyCollection<T>(items.ToList());
    }
}
