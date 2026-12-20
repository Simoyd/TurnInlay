using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using TurnInlay.Core;
using static TurnInlay.Runtime.NativeJson;

namespace TurnInlay.Runtime;

public sealed partial class TurnInlayRuntimeSession : ITurnInlaySession, ITurnInlayPromptSubmissionSession,
    ITurnInlayActiveRunPromptSession, ITurnInlayPendingInputSession, ITurnInlayAgentSession, ITurnInlayBackgroundActivitySession,
    ITurnInlayCommandSession, ITurnInlayShellCommandSession, ITurnInlayFileMentionSession,
    ITurnInlayConversationLifecycleSession, ITurnInlaySessionCatalogSession, ITurnInlayRuntimeActionSession,
    ITurnInlaySnapshotSession, ITurnInlayApprovalHistorySession, ITurnInlayTranscriptHistorySession,
    ITurnInlayChildTaskLifecycleSession, ITurnInlayChildTaskActivitySession, ITurnInlayRoutedPendingInteractionSession, ITurnInlayTaskProgressSession,
    ITurnInlayStagedContextSession, ITurnInlayStagedContextStatusSession, ITurnInlayVisibleContextSession
{
    private readonly TurnInlayRuntimeConfiguration _configuration;
    private readonly string? _storageRoot;
    private readonly TurnInlayPersistenceOptions _persistence;
    private readonly ITurnInlaySidecarLeaseProvider _leaseProvider;
    private readonly Func<Uri, HttpClient>? _clientFactory;
    private readonly TurnInlayWorkspaceIdentityComparer _directories;
    private readonly object _sync = new();
    private readonly SemaphoreSlim _operations = new(1, 1);
    private readonly SemaphoreSlim _catalogGate = new(1, 1);
    private readonly CancellationTokenSource _lifetime = new();
    private readonly List<(EventHandler<TurnInlaySessionChangedEventArgs> Handler, BoundedSemanticObserverLane<TurnInlaySessionChangedEventArgs> Lane)> _observers = [];
    private readonly Queue<TurnInlayRuntimeDiagnosticEvent> _diagnostics = new();
    private HttpClient? _client;
    private TurnInlaySidecarLease? _lease;
    private TurnInlayGlobalEventHub? _hub;
    private bool _ownsHub;
    private TurnInlayGlobalEventSubscription? _events;
    private TurnInlayGlobalEventSubscription? _catalogEvents;
    private TurnInlayNativeSessionState _native = new();
    private List<JsonObject>? _baselineEvents;
    // Pane identity is fixed; native session placement may move repeatedly during its lifetime.
    private string _rootDirectory;
    private volatile string _directory;
    private TurnInlayModelSelection? _model;
    private string? _agent;
    private bool _initialized;
    private bool _disposed;
    private Exception? _streamFailure;
    private bool _reconnecting;
    private Task? _reconnectTask;
    private long _generation;
    private long _locationGeneration;
    private long _diagnosticSequence;
    internal sealed record Catalog(
        IReadOnlyList<TurnInlayModelOption> Models,
        TurnInlayModelSelection? DefaultModel,
        IReadOnlyList<TurnInlayAgentOption> Agents,
        IReadOnlyList<TurnInlayCommandOption> Commands,
        IReadOnlyList<TurnInlaySkillOption> Skills);

    internal Catalog RuntimeBootstrapFacts { get; private set; } = new([], null, [], [], []);

    public TurnInlayRuntimeSession(TurnInlayRuntimeConfiguration configuration) : this(configuration, null, null) { }
    public TurnInlayRuntimeSession(TurnInlayRuntimeConfiguration configuration, string? storageRoot, TurnInlayPersistenceOptions? persistenceOptions)
        : this(configuration, null, storageRoot, persistenceOptions) { }
    internal TurnInlayRuntimeSession(TurnInlayRuntimeConfiguration configuration, HttpClient? httpClient,
        string? storageRoot = null, TurnInlayPersistenceOptions? persistenceOptions = null,
        ITurnInlaySidecarLeaseProvider? sidecarLeaseProvider = null, Func<Uri, HttpClient>? httpClientFactory = null,
        TurnInlayWorkspaceIdentityComparer? workspaceIdentityComparer = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentException.ThrowIfNullOrWhiteSpace(configuration.WorkspacePath);
        _configuration = configuration;
        _storageRoot = storageRoot;
        _persistence = persistenceOptions ?? TurnInlayPersistenceOptions.Disabled;
        _leaseProvider = sidecarLeaseProvider ?? TurnInlaySharedSidecarLeaseManager.Shared;
        _clientFactory = httpClientFactory;
        AcquisitionKind = configuration.ServerEndpoint is not null ? TurnInlayRuntimeAcquisitionKind.ExternalEndpoint : configuration.AcquisitionKind;
        _directories = workspaceIdentityComparer ?? TurnInlayWorkspaceIdentityComparer.For(AcquisitionKind);
        if (configuration.AcquisitionKind == TurnInlayRuntimeAcquisitionKind.ManagedWsl && configuration.ServerEndpoint is not null)
            throw new ArgumentException("Managed WSL endpoint ownership belongs to Runtime.", nameof(configuration));
        if (AcquisitionKind == TurnInlayRuntimeAcquisitionKind.ExternalEndpoint && configuration.ServerEndpoint is null && httpClient is null)
            throw new ArgumentException("External acquisition requires ServerEndpoint.", nameof(configuration));
        if (configuration.ServerEndpoint is null && configuration.ServerWorkspacePath is not null)
            throw new ArgumentException("ServerWorkspacePath requires an external endpoint.", nameof(configuration));
        ExecutionTarget = configuration.ExecutionTarget ?? new(TurnInlayRuntimeTargetKind.CurrentProcess);
        if (AcquisitionKind == TurnInlayRuntimeAcquisitionKind.ManagedWsl
            && (ExecutionTarget.Kind != TurnInlayRuntimeTargetKind.WslDistro
                || !TurnInlayManagedWslWorkspaceInput.IsSupportedManagedUbuntuDistroName(ExecutionTarget.Authority ?? "")
                || ExecutionTarget.WorkspacePath?.StartsWith('/') != true))
            throw new ArgumentException("Managed WSL requires a supported explicit distro and absolute Linux workspace.", nameof(configuration));
        if (AcquisitionKind == TurnInlayRuntimeAcquisitionKind.BuiltInCurrentRid && ExecutionTarget.Kind != TurnInlayRuntimeTargetKind.CurrentProcess)
            throw new ArgumentException("Built-in current-RID acquisition requires the current process target.", nameof(configuration));
        _rootDirectory = _directory = AcquisitionKind == TurnInlayRuntimeAcquisitionKind.ManagedWsl ? ExecutionTarget.WorkspacePath!
            : configuration.ServerWorkspacePath ?? _directories.NormalizePath(configuration.WorkspacePath);
        _client = httpClient;
        _model = configuration.PreferredModel;
        _agent = configuration.PreferredAgent;
    }

    public string SessionId { get; private set; } = "";
    public string ExecutionDirectory => _directory;
    public string? Title { get; private set; }
    public TurnInlaySessionState State { get; private set; } = TurnInlaySessionState.Uninitialized;
    public string StatusText { get; private set; } = "Not started";
    public string? LastError { get; private set; }
    public bool IsBusy => State is TurnInlaySessionState.Initializing or TurnInlaySessionState.Running or TurnInlaySessionState.WaitingForApproval or TurnInlaySessionState.WaitingForTool or TurnInlaySessionState.Cancelling;
    public bool CanCancel => State is TurnInlaySessionState.Running or TurnInlaySessionState.WaitingForApproval or TurnInlaySessionState.WaitingForTool;
    public bool CanSubmitActiveRunPrompt => _initialized && !_reconnecting && _streamFailure is null && State is TurnInlaySessionState.Running or TurnInlaySessionState.WaitingForTool;
    public IReadOnlyList<TurnInlayMessage> Messages { get; private set; } = [];

    public TurnInlayTranscriptInput CaptureTranscriptInput()
    {
        lock (_sync)
            return new(SessionId, Messages, State, Capabilities)
            {
                Baseline = TranscriptBaseline,
                SelectedRegion = SelectedCompactionRegion,
                RetiredOwnerIds = PhysicallyRetiredTranscriptOwnerIds,
                TodoItems = TodoItems,
                ChildTasks = ChildTaskLifecycles,
                ChildTaskActivity = ChildTaskActivitySummaries,
            };
    }
    public IReadOnlyList<TurnInlayToolActivity> ToolActivities { get; private set; } = [];
    public IReadOnlyList<TurnInlayPendingInput> PendingInputs { get; private set; } = [];
    public TurnInlayApprovalRequest? PendingApproval { get; private set; }
    public TurnInlayQuestionRequest? PendingQuestion { get; private set; }
    public IReadOnlyList<TurnInlayApprovalHistoryRecord> ApprovalHistory { get; private set; } = [];
    public TurnInlaySessionCapabilities Capabilities { get; private set; } = TurnInlaySessionCapabilities.Empty;
    internal TurnInlayRuntimeAcquisitionKind AcquisitionKind { get; }
    internal TurnInlayRuntimeExecutionTarget ExecutionTarget { get; }

    public event EventHandler<TurnInlaySessionChangedEventArgs>? Changed
    {
        add
        {
            if (value is null) return;
            lock (_sync)
            {
                if (_disposed) return;
                _observers.Add((value, new(1, _ => "session", (a, b) => new(a.Kind | b.Kind), args => value(this, args))));
            }
        }
        remove
        {
            lock (_sync)
            {
                var index = _observers.FindLastIndex(item => item.Handler == value);
                if (index < 0) return;
                _observers[index].Lane.Stop(); _observers.RemoveAt(index);
            }
        }
    }
    public event EventHandler<TurnInlaySessionCatalogInvalidatedEventArgs>? SessionCatalogInvalidated;

    private void Notify(TurnInlaySessionChangeKind kind = TurnInlaySessionChangeKind.All)
    {
        lock (_sync) foreach (var observer in _observers) observer.Lane.Publish(new(kind));
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lifetime.Token);
        cancellationToken = linked.Token;
        await _operations.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_initialized) return;
            _directory = _rootDirectory;
            State = TurnInlaySessionState.Initializing; StatusText = "Starting native OpenCode"; Notify();
            if (_client is null)
            {
                Uri endpoint;
                if (_configuration.ServerEndpoint is { } external) endpoint = TurnInlaySidecarConnectionSecurity.ValidateAdvancedEndpoint(external);
                else
                {
                    _lease = await _leaseProvider.AcquireAsync(new(_directory, _configuration.Hostname, _configuration.Port,
                        _configuration.PureMode, AcquisitionKind, ExecutionTarget.Kind, ExecutionTarget.Authority,
                        AcquisitionKind == TurnInlayRuntimeAcquisitionKind.BuiltInCurrentRid ? TurnInlaySidecarConnectionSecurity.ResolvePrivateSidecarStateRoot(_configuration.PrivateSidecarStateRoot) : null,
                        ResolveManagedWslScope()), cancellationToken).ConfigureAwait(false);
                    endpoint = TurnInlaySidecarConnectionSecurity.ValidateBuiltInEndpoint(_lease.Endpoint, _configuration.Hostname, _configuration.Port);
                }
                _client = _clientFactory?.Invoke(endpoint) ?? TurnInlaySidecarConnectionSecurity.CreateNoRedirectHttpClient(endpoint);
                _client.BaseAddress ??= endpoint;
            }
            _client.Timeout = Timeout.InfiniteTimeSpan;
            TurnInlaySidecarConnectionSecurity.ApplyAuthorization(_client, _lease?.Credentials);
            await RequestAsync(HttpMethod.Get, "/api/info", null, cancellationToken).ConfigureAwait(false);
            var location = await RequestAsync(HttpMethod.Get, LocationPath("/api/location"), null, cancellationToken).ConfigureAwait(false);
            _rootDirectory = _directory = ReadDirectory(location);
            _hub = _lease?.GlobalEventHub;
            if (_hub is null)
            {
                _ownsHub = true;
                _hub = new(_client.BaseAddress!, _clientFactory, _lease?.Credentials, _directories, _lease?.IsRunning, AcquisitionKind);
            }
            _catalogEvents = await _hub.SubscribeAsync(_directory, null, HandleCatalogEventAsync, cancellationToken).ConfigureAwait(false);
            ObserveFailure(_catalogEvents, null);
            await LoadCatalogAsync(cancellationToken).ConfigureAwait(false);
            _initialized = true;
            var existing = _configuration.ExistingSessionId;
            if (existing is null && _configuration.RestoreLatestAutosaveOnStart) existing = await ReadAutosaveReferenceAsync(cancellationToken).ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(existing)) await BindAsync(existing, false, cancellationToken).ConfigureAwait(false);
            else if (_configuration.CreateSessionOnStart) await BindAsync(CreateId("ses_"), true, cancellationToken).ConfigureAwait(false);
            else { lock (_sync) PublishState(); Notify(); }
        }
        catch (Exception error)
        {
            lock (_sync) { LastError = SafeError(error); State = TurnInlaySessionState.Faulted; StatusText = LastError; }
            Notify();
            _initialized = false;
            await ReleaseTransportAsync().ConfigureAwait(false);
            throw;
        }
        finally { _operations.Release(); }
    }

    // V2 session routes resolve their own placement by exact ID. Location routes carry an
    // explicit captured location instead of mutating HttpClient headers during concurrent reads.
    private string LocationPath(string path, string? directory = null) => path + (path.Contains('?') ? "&" : "?") + "location[directory]=" + Uri.EscapeDataString(directory ?? _directory);
    private string SessionPath(string suffix = "") => "/api/session/" + Uri.EscapeDataString(SessionId) + suffix;

    private Task<JsonObject> RequestAsync(HttpMethod method, string path, object? body, CancellationToken cancellationToken, long? maxResponseBytes = null)
        => RequestAsync(method, path, body, async (response, token) =>
        {
            if (response.StatusCode == HttpStatusCode.NoContent) return new JsonObject();
            if (maxResponseBytes is { } limit) await response.Content.LoadIntoBufferAsync(limit, token).ConfigureAwait(false);
            await using var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
            return await JsonNode.ParseAsync(stream, cancellationToken: token).ConfigureAwait(false) as JsonObject
                ?? throw new InvalidDataException("Native API response is not an object.");
        }, cancellationToken);

    private async Task<T> RequestAsync<T>(HttpMethod method, string path, object? body,
        Func<HttpResponseMessage, CancellationToken, Task<T>> read, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_lease?.IsRunning() == false) throw new IOException("The owned OpenCode sidecar exited.");
        if (method != HttpMethod.Get)
        {
            lock (_sync)
            {
                EnsureTransport();
                if (_reconnecting) throw new InvalidOperationException("Native event baseline is being reconciled.");
            }
        }
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lifetime.Token);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        using var request = new HttpRequestMessage(method, path) { Content = body is null ? null : JsonContent.Create(body) };
        var client = _client ?? throw new InvalidOperationException("Native transport is no longer available.");
        var expectedUri = new Uri(client.BaseAddress!, path);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
        timeout.Token.ThrowIfCancellationRequested();
        TurnInlaySidecarConnectionSecurity.EnsureExactResponseUri(expectedUri, response);
        // Status only: native error/config payloads can contain provider secrets and request overlays.
        if (!response.IsSuccessStatusCode) throw new HttpRequestException($"Native OpenCode request failed ({(int)response.StatusCode}).", null, response.StatusCode);
        return await read(response, timeout.Token).ConfigureAwait(false);
    }

    private async Task BindAsync(string id, bool create, CancellationToken cancellationToken)
    {
        if (_events is not null) await _events.DisposeAsync().ConfigureAwait(false);
        long generation;
        lock (_sync)
        {
            generation = ++_generation;
            ClearChildTasks();
            RetireSelectedRegion();
            Volatile.Write(ref _retiredTranscriptOwners, _retiredTranscriptOwners.Clear());
            _stagedRetiredOwners.Clear();
            _presentationRevertThrough = -1;
            SessionId = id; _native = new(); _baselineEvents = []; _streamFailure = null;
            TodoItems = [];
            TranscriptBaseline = TurnInlayTranscriptBaseline.Empty; Messages = [];
            State = TurnInlaySessionState.Initializing; StatusText = "Loading native session";
        }
        _events = await _hub!.SubscribeAsync(_directory, id, (envelope, token) => HandleSessionEventAsync(generation, envelope, token), cancellationToken).ConfigureAwait(false);
        ObserveFailure(_events, generation);
        if (create)
        {
            var body = new JsonObject { ["id"] = id, ["location"] = new JsonObject { ["directory"] = _directory } };
            if (_configuration.SessionTitle is { } title) body["title"] = title;
            if (_model is not null) body["model"] = NativeJson.Model(_model);
            if (_agent is not null) body["agent"] = _agent;
            var created = await RequestAsync(HttpMethod.Post, "/api/session", body, cancellationToken).ConfigureAwait(false);
            if (String(created["data"], "id") != id) throw new InvalidDataException("Native create response identity does not match the request.");
            EnsureLocation(created["data"]?["location"]);
        }
        // All reads start after subscription. While they are in flight the single consumer records
        // native events; the baseline and their typed reductions publish atomically under _sync.
        var transcript = await RequestAsync(HttpMethod.Get, TranscriptPath(), null, cancellationToken).ConfigureAwait(false);
        var permissions = await RequestAsync(HttpMethod.Get, SessionPath("/permission"), null, cancellationToken).ConfigureAwait(false);
        var forms = await RequestAsync(HttpMethod.Get, SessionPath("/form"), null, cancellationToken).ConfigureAwait(false);
        var active = await RequestAsync(HttpMethod.Get, "/api/session/active", null, cancellationToken).ConfigureAwait(false);
        bool moved;
        while (true)
        {
            await _events.DrainAsync(cancellationToken).ConfigureAwait(false);
            lock (_sync)
            {
                EnsureTransport();
                if (!_baselineEvents!.Any(e => IsTranscriptBoundary(e) && Number(e["durable"], "seq") > Number(transcript["data"], "through")))
                {
                    LoadNativeTranscript(transcript);
                    RestoreApprovalHistory();
                    foreach (var request in Objects(permissions["data"]).Where(p => String(p, "sessionID") == id)) _native.AskPermission(request);
                    foreach (var form in Objects(forms["data"]).Where(p => String(p, "sessionID") == id)) _native.Forms[String(form, "id")!] = Copy(form);
                    _native.Running = active["data"]?[id] is not null;
                    foreach (var envelope in _baselineEvents) ApplyNativeEvent(envelope);
                    _baselineEvents = null;
                    moved = AdoptNativeDirectory();
                    PublishState();
                    break;
                }
            }
            // A boundary arrived during this read, so its new seam must be loaded before publication.
            transcript = await RequestAsync(HttpMethod.Get, TranscriptPath(), null, cancellationToken).ConfigureAwait(false);
            active = await RequestAsync(HttpMethod.Get, "/api/session/active", null, cancellationToken).ConfigureAwait(false);
        }
        if (moved) await LoadCatalogAsync(cancellationToken).ConfigureAwait(false);
        await RefreshChildTasksAsync(generation, cancellationToken).ConfigureAwait(false);
        Notify();
        await SaveReferenceAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task HandleSessionEventAsync(long generation, JsonObject envelope, CancellationToken cancellationToken)
    {
        // Compaction/revert change the canonical window. Refresh only at these native boundaries,
        // not by polling or replaying archived bodies. The event consumer remains serial.
        var type = String(envelope, "type");
        var eventSession = String(envelope["data"], "sessionID") ?? String(envelope["data"]?["form"], "sessionID");
        lock (_sync) if (_disposed || generation != _generation) return;
        if (eventSession != SessionId && type != "location.shutdown")
        {
            await HandleChildEventAsync(generation, eventSession, envelope, cancellationToken).ConfigureAwait(false);
            return;
        }
        bool refresh;
        lock (_sync)
        {
            refresh = !_disposed && generation == _generation && _baselineEvents is null
                && Number(envelope["durable"], "seq") > _native.Through && IsTranscriptBoundary(envelope);
            // Physical ownership is not a read-model watermark: a refresh may already cover
            // a later commit whose retirement side effect still has to run exactly once.
            if (_baselineEvents is null && type?.StartsWith("session.revert.", StringComparison.Ordinal) == true
                && Number(envelope["durable"], "seq") is { } revertSequence && revertSequence > _presentationRevertThrough)
            {
                _presentationRevertThrough = revertSequence;
                RetireRevertedPresentation(envelope);
            }
        }
        var transcript = refresh ? await RequestAsync(HttpMethod.Get, TranscriptPath(), null, cancellationToken).ConfigureAwait(false) : null;
        var active = refresh ? await RequestAsync(HttpMethod.Get, "/api/session/active", null, cancellationToken).ConfigureAwait(false) : null;
        bool moved = false;
        TurnInlaySessionChangeKind changes = TurnInlaySessionChangeKind.None;
        TurnInlaySessionBoundTaskKey? invocation = null;
        lock (_sync)
        {
            if (_disposed || generation != _generation) return;
            if (_baselineEvents is not null) _baselineEvents.Add(Copy(envelope));
            else
            {
                var previousState = State;
                var previousStatus = StatusText;
                var previousError = LastError;
                var previousPending = PendingInputs;
                var previousContext = StagedContextStatus;
                invocation = EventChildTask(envelope);
                if (transcript is not null)
                {
                    LoadNativeTranscript(transcript);
                    _native.Running = active!["data"]?[SessionId] is not null;
                }
                ApplyNativeEvent(envelope);
                var selectedChanged = ApplySelectedEvent(envelope);
                moved = AdoptNativeDirectory();
                invocation ??= EventChildTask(envelope);
                changes = refresh ? TurnInlaySessionChangeKind.All : EventChanges(envelope);
                if (invocation is not null) changes |= TurnInlaySessionChangeKind.Children;
                PublishState(changes, refreshPendingInputs: refresh || type?.StartsWith("session.inbox.", StringComparison.Ordinal) == true
                    || type?.StartsWith("session.execution.", StringComparison.Ordinal) == true || type == "session.compaction.started");
                if (previousState == State && previousStatus == StatusText && previousPending.SequenceEqual(PendingInputs)
                    && previousContext == StagedContextStatus) changes &= ~TurnInlaySessionChangeKind.State;
                if (previousError == LastError) changes &= ~TurnInlaySessionChangeKind.Error;
                if (selectedChanged) changes |= TurnInlaySessionChangeKind.Transcript;
            }
            RecordEvent(envelope);
        }
        // Catalog I/O belongs to its existing independent consumer. Blocking this lane
        // would prevent a later move from retiring a slow/failing old-directory read.
        if (moved) _catalogEvents?.EnqueueOperation(LoadCatalogAsync);
        if (type == "session.background.changed" || refresh)
            await RefreshChildTasksAsync(generation, cancellationToken, changedBackgroundOnly: !refresh).ConfigureAwait(false);
        else if (invocation is not null)
            await RefreshChildTasksAsync(generation, cancellationToken, refreshBackground: false, invocation: invocation).ConfigureAwait(false);
        Notify(changes);
    }

    private TurnInlaySessionChangeKind EventChanges(JsonObject envelope)
    {
        var type = String(envelope, "type");
        if (type is "location.shutdown" or "session.background.changed") return TurnInlaySessionChangeKind.None;
        if (type == "session.renamed") return TurnInlaySessionChangeKind.Title;
        if (type == "session.context.status") return TurnInlaySessionChangeKind.State;
        if (type?.StartsWith("session.text.", StringComparison.Ordinal) == true
            || type?.StartsWith("session.reasoning.", StringComparison.Ordinal) == true
            || type?.StartsWith("session.step.", StringComparison.Ordinal) == true
            || type?.StartsWith("session.retry.", StringComparison.Ordinal) == true)
            return TurnInlaySessionChangeKind.Transcript;
        if (type?.StartsWith("session.tool.", StringComparison.Ordinal) == true
            || type?.StartsWith("session.shell.", StringComparison.Ordinal) == true)
        {
            var todo = type == "session.tool.success" && String(EventTool(envelope), "name") == "todowrite";
            return TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.ToolActivity | TurnInlaySessionChangeKind.State
                | (todo ? TurnInlaySessionChangeKind.TaskProgress : TurnInlaySessionChangeKind.None);
        }
        if (type?.StartsWith("permission.", StringComparison.Ordinal) == true)
            return TurnInlaySessionChangeKind.Approval | TurnInlaySessionChangeKind.State;
        if (type?.StartsWith("form.", StringComparison.Ordinal) == true)
            return TurnInlaySessionChangeKind.Question | TurnInlaySessionChangeKind.State;
        if (type?.StartsWith("session.execution.", StringComparison.Ordinal) == true
            || type?.StartsWith("session.inbox.", StringComparison.Ordinal) == true)
            return TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.State | TurnInlaySessionChangeKind.Error | TurnInlaySessionChangeKind.Capabilities;
        if (type is "session.agent.selected" or "session.model.selected" or "session.context.visible" or "session.moved")
            return TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.Capabilities;
        if (type == "session.compaction.started")
            return TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.State | TurnInlaySessionChangeKind.Capabilities;
        if (type?.StartsWith("session.compaction.", StringComparison.Ordinal) == true
            || type is "session.synthetic" or "session.instructions.updated" or "session.skill.activated")
            return TurnInlaySessionChangeKind.Transcript;
        // Remaining native facts (usage, policy metadata, viewed/archive markers) do
        // not change this reducer's published models. Boundary reloads use All above.
        return TurnInlaySessionChangeKind.None;
    }

    private static bool IsTranscriptBoundary(JsonObject envelope) => String(envelope, "type") is { } type
        && (type == "session.compaction.ended" || type.StartsWith("session.revert.", StringComparison.Ordinal));

    private async Task HandleCatalogEventAsync(JsonObject envelope, CancellationToken cancellationToken)
    {
        var type = String(envelope, "type")!;
        // A deferred plugin registration can invalidate catalogs without a Location.
        // Read only our own current Location, retiring queued notifications from a former one.
        if (envelope["location"] is { } location && !_directories.AreEquivalent(ReadDirectory(location), _directory)) return;
        if (IsCatalogUpdate(type))
            await LoadCatalogAsync(cancellationToken).ConfigureAwait(false);
        if (type is "session.created" or "session.deleted" or "session.renamed" or "session.archived" or "session.unarchived")
        {
            var args = new TurnInlaySessionCatalogInvalidatedEventArgs(TurnInlaySessionCatalogInvalidationKind.SessionsChanged, String(envelope["data"], "sessionID"));
            foreach (var callback in SessionCatalogInvalidated?.GetInvocationList() ?? [])
            {
                try { ((EventHandler<TurnInlaySessionCatalogInvalidatedEventArgs>)callback)(this, args); }
                catch { /* An observer does not own the shared stream. */ }
            }
        }
    }

    private void ObserveFailure(TurnInlayGlobalEventSubscription subscription, long? generation)
    {
        var observedHub = _hub;
        _ = subscription.Completion.ContinueWith(task =>
        {
            if (!task.IsFaulted) return;
            lock (_sync)
            {
                if (_disposed || observedHub != _hub || generation is not null && generation != _generation) return;
                if (_streamFailure is not null && _streamFailure is not NativeEventTransportException) return;
                _streamFailure = task.Exception!.GetBaseException();
                RetireSelectedRegion();
                PublishState();
                if (_initialized && !_lifetime.IsCancellationRequested && !_reconnecting && AcquisitionKind == TurnInlayRuntimeAcquisitionKind.ExternalEndpoint
                    && _streamFailure is NativeEventTransportException)
                {
                    _reconnecting = true;
                    _reconnectTask = Task.Run(ReconnectAsync);
                }
            }
            Notify();
        }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }

    private async Task ReconnectAsync()
    {
        try
        {
            // Retain the previous external route's one-second reconnect cadence. No write is retried.
            while (!_lifetime.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromSeconds(1), _lifetime.Token).ConfigureAwait(false);
                await _operations.WaitAsync(_lifetime.Token).ConfigureAwait(false);
                try
                {
                    lock (_sync)
                    {
                        // A mutation/consumer failure may have superseded the original disconnect
                        // while the operation gate was held. Never turn that terminal outcome into recovery.
                        if (_streamFailure is not NativeEventTransportException) { _reconnecting = false; return; }
                    }
                    if (_events is not null) { await _events.DisposeAsync().ConfigureAwait(false); _events = null; }
                    if (_catalogEvents is not null) { await _catalogEvents.DisposeAsync().ConfigureAwait(false); _catalogEvents = null; }
                    if (_hub is not null) await _hub.DisposeAsync().ConfigureAwait(false);
                    _hub = new(_client!.BaseAddress!, _clientFactory, workspaceIdentityComparer: _directories, acquisitionKind: AcquisitionKind);
                    _catalogEvents = await _hub.SubscribeAsync(_directory, null, HandleCatalogEventAsync, _lifetime.Token).ConfigureAwait(false);
                    ObserveFailure(_catalogEvents, null);
                    await LoadCatalogAsync(_lifetime.Token).ConfigureAwait(false);
                    if (SessionId.Length > 0) await BindAsync(SessionId, false, _lifetime.Token).ConfigureAwait(false);
                    lock (_sync) { _streamFailure = null; _reconnecting = false; PublishState(); }
                    Notify();
                    return;
                }
                catch (Exception) when (!_lifetime.IsCancellationRequested && _hub?.Failure is NativeEventTransportException
                    && (_streamFailure is null || _streamFailure is NativeEventTransportException))
                { lock (_sync) _streamFailure = _hub.Failure; }
                finally { _operations.Release(); }
            }
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        { lock (_sync) _reconnecting = false; }
        catch (Exception error)
        {
            lock (_sync) { _streamFailure = error; _reconnecting = false; PublishState(); }
        }
        finally { Notify(); }
    }

    private void EnsureTransport()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_hub?.Failure is { } failure) throw new InvalidOperationException("Native event ownership was lost.", failure);
        if (_streamFailure is not null) throw new InvalidOperationException("Native event ownership was lost; reattach the session.", _streamFailure);
    }
    private static string ReadDirectory(JsonNode? location) => String(location, "directory") is { } directory && !string.IsNullOrWhiteSpace(directory)
        ? directory : throw new InvalidDataException("Native location did not resolve a directory.");

    private void EnsureLocation(JsonNode? location, string? expectedDirectory = null)
    {
        if (!_directories.AreEquivalent(ReadDirectory(location), expectedDirectory ?? _directory))
            throw new InvalidDataException("Native session location does not match this runtime's location.");
    }

    private void ApplyNativeEvent(JsonObject envelope)
    {
        // Shutdown has no session ID. Check it in the ordered consumer, after any preceding
        // moves (including buffered moves covered by a newer baseline), not in the shared reader.
        if (String(envelope, "type") == "location.shutdown"
            && !_directories.AreEquivalent(ReadDirectory(envelope["location"]), ReadDirectory(_native.Info["location"]))) return;
        _native.Apply(envelope);
    }

    private bool AdoptNativeDirectory()
    {
        var directory = ReadDirectory(_native.Info["location"]);
        if (string.Equals(directory, _directory, StringComparison.Ordinal)) return false;
        _directory = directory;
        ++_locationGeneration;
        _catalogEvents?.SetDirectory(directory);
        return true;
    }

    private void LoadNativeTranscript(JsonObject response)
    {
        if (response["data"] is not JsonObject view || String(view["session"], "id") != SessionId)
            throw new InvalidDataException("Native transcript does not belong to the attached session.");
        _ = ReadDirectory(view["session"]?["location"]);
        _native.LoadTranscript(view);
    }

    private void PublishState(TurnInlaySessionChangeKind changes = TurnInlaySessionChangeKind.All, bool refreshPendingInputs = true)
    {
        if (changes.HasFlag(TurnInlaySessionChangeKind.Title)) Title = String(_native.Info, "title");
        Volatile.Write(ref _stagedContextStatus, _native.StagedContextStatus);
        if (refreshPendingInputs && changes.HasFlag(TurnInlaySessionChangeKind.State)) PendingInputs = _native.ProjectPendingInputs();
        if (changes.HasFlag(TurnInlaySessionChangeKind.Transcript))
        {
            Messages = _native.ProjectMessages(PendingInputs);
            PublishTranscript();
        }
        if (changes.HasFlag(TurnInlaySessionChangeKind.ToolActivity))
            ToolActivities = Messages.SelectMany(message => message.Parts.OfType<TurnInlayToolMessagePart>().Select(tool =>
                new TurnInlayToolActivity(tool.CallId, tool.ToolName, tool.Status, tool.Title, tool.Summary, message.CreatedAt) { SourceMessageId = message.Id })).ToArray();
        if (changes.HasFlag(TurnInlaySessionChangeKind.Approval))
        {
            PendingApproval = _native.Permissions.Values.Select(request => TurnInlayNativeSessionState.NormalizePermission(request) with
            { IsChildOwned = String(_native.Info, "parentID") is not null, ProjectId = String(_native.Info, "projectID") }).FirstOrDefault();
            ApprovalHistory = _native.ApprovalHistory.Values.Concat(_childReceipts.Values.SelectMany(receipt => receipt.History))
                .DistinctBy(record => (record.SessionId, record.RequestId)).ToArray();
        }
        if (changes.HasFlag(TurnInlaySessionChangeKind.Question)) PendingQuestion = _native.Forms.Values.Select(NormalizeForm).FirstOrDefault();
        if (changes.HasFlag(TurnInlaySessionChangeKind.TaskProgress)) TodoItems = _native.Todos;
        if (changes.HasFlag(TurnInlaySessionChangeKind.Children)) PublishChildTasks();
        if (changes.HasFlag(TurnInlaySessionChangeKind.Error)) LastError = _streamFailure is null ? _native.LastError : SafeError(_streamFailure);
        if (changes.HasFlag(TurnInlaySessionChangeKind.State)) PublishExecutionState();
        if (changes.HasFlag(TurnInlaySessionChangeKind.Capabilities)) PublishCapabilities();
    }

    private void PublishExecutionState()
    {
        State = _disposed ? TurnInlaySessionState.Disposed : _streamFailure is not null ? TurnInlaySessionState.Faulted
            : PendingApproval is not null || PendingQuestion is not null ? TurnInlaySessionState.WaitingForApproval
            : _native.Running ? ToolActivities.Any(t => t.Status is TurnInlayToolStatus.Pending or TurnInlayToolStatus.Running) ? TurnInlaySessionState.WaitingForTool : TurnInlaySessionState.Running
            : TurnInlaySessionState.Ready;
        StatusText = State switch
        {
            TurnInlaySessionState.Faulted => LastError ?? "Native stream failed", TurnInlaySessionState.Disposed => "Disposed",
            TurnInlaySessionState.WaitingForApproval => PendingApproval is not null ? "Waiting for approval" : "Waiting for an answer",
            TurnInlaySessionState.WaitingForTool => "Running tools", TurnInlaySessionState.Running => "Running",
            _ => PendingInputs.Count > 0 ? "Ready — pending inputs are parked" : LastError is not null ? "Ready — last execution failed" : "Ready",
        };
    }

    private void PublishCapabilities()
    {
        var catalog = RuntimeBootstrapFacts;
        _model = Model(_native.Info["model"]) ?? _model ?? catalog.DefaultModel;
        _agent = String(_native.Info, "agent") ?? _agent;
        var selected = catalog.Models.FirstOrDefault(m => m.ProviderId == _model?.ProviderId && m.ModelId == _model?.ModelId);
        var sources = DeliveredActionSources();
        var actions = new[] { TurnInlayRuntimeActionKind.Compact, TurnInlayRuntimeActionKind.Undo, TurnInlayRuntimeActionKind.Redo, TurnInlayRuntimeActionKind.Fork }
            .Select(kind => new TurnInlayRuntimeActionOption(kind, kind.ToString())
            {
                DisabledReason = SessionId.Length == 0 ? "No active session" : _native.Running && kind is not (TurnInlayRuntimeActionKind.Compact or TurnInlayRuntimeActionKind.Undo) ? "Session is running"
                    : kind == TurnInlayRuntimeActionKind.Redo && _native.RevertMessageId is null ? "No staged revert" : null,
                SupportedSourceMessageIds = kind is TurnInlayRuntimeActionKind.Undo or TurnInlayRuntimeActionKind.Fork ? sources : [],
            }).ToArray();
        Capabilities = new()
        {
            SupportsModelSelection = true, SupportsVariantSelection = selected?.Variants.Count > 0,
            SupportsMarkdown = true, SupportsReasoning = true, SupportsCompactionMarkers = true, SupportsCompactionRecall = true,
            SupportsApprovalHandling = true, SupportsDiagnostics = true, SupportsMessageActions = true,
            SupportsAgentSelection = true, SupportsAgentMentions = true, SupportsFileMentions = true,
            SupportsSlashCommands = true, SupportsShellCommands = true, SupportsRuntimeActions = true,
            SupportsSessionCatalog = true, SupportsActiveRunPromptFollowUp = true, SupportsTaskProgress = true,
            SupportsStagedContext = true, SupportsVisibleContextHistory = true,
            ProviderCatalogRouteState = TurnInlayRuntimeRouteSupport.Supported, SessionCatalogRouteState = TurnInlayRuntimeRouteSupport.Supported,
            CompactionRecallRouteState = TurnInlayRuntimeRouteSupport.Supported, StagedContextRouteState = TurnInlayRuntimeRouteSupport.Supported,
            VisibleContextHistoryRouteState = TurnInlayRuntimeRouteSupport.Supported, TaskProgressRouteState = TurnInlayRuntimeRouteSupport.Supported,
            AvailableModels = catalog.Models, CurrentModel = _model, CurrentVariant = _model?.Variant, AvailableVariants = selected?.Variants ?? [],
            AvailableAgents = catalog.Agents, CurrentAgent = _agent, AvailableCommands = catalog.Commands, AvailableSkills = catalog.Skills, RuntimeActions = actions,
        };
    }

    private async Task RunOperationAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken)
    {
        lock (_sync)
        {
            EnsureTransport();
            if (_reconnecting) throw new InvalidOperationException("Native event baseline is being reconciled.");
        }
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lifetime.Token);
        await _operations.WaitAsync(linked.Token).ConfigureAwait(false);
        try { EnsureTransport(); if (_reconnecting) throw new InvalidOperationException("Native event baseline is being reconciled."); if (!_initialized) throw new InvalidOperationException("Initialize the session first."); await action(linked.Token).ConfigureAwait(false); }
        catch (Exception error)
        {
            lock (_sync)
            {
                if (_baselineEvents is not null) _streamFailure = error;
                _native.LastError = error is OperationCanceledException ? "Request cancelled; admission may be unknown." : SafeError(error);
                PublishState();
            }
            Notify(); throw;
        }
        finally { _operations.Release(); }
    }

    private async Task EnsureSessionAsync(CancellationToken cancellationToken)
    {
        if (SessionId.Length == 0) await BindAsync(CreateId("ses_"), true, cancellationToken).ConfigureAwait(false);
    }

    public Task StartNewConversationAsync(CancellationToken cancellationToken = default) => RunOperationAsync(async token =>
    {
        if (IsBusy) throw new InvalidOperationException("Stop the active execution before starting a new conversation.");
        bool moved;
        lock (_sync)
        {
            ++_generation;
            ClearChildTasks();
            RetireSelectedRegion();
            Volatile.Write(ref _retiredTranscriptOwners, _retiredTranscriptOwners.Clear());
            _stagedRetiredOwners.Clear();
            _presentationRevertThrough = -1;
            SessionId = ""; _native = new(); _baselineEvents = null;
            moved = !string.Equals(_directory, _rootDirectory, StringComparison.Ordinal);
            _directory = _rootDirectory;
            if (moved) ++_locationGeneration;
            _catalogEvents?.SetDirectory(_directory);
            PublishState();
        }
        if (_events is not null) { await _events.DisposeAsync().ConfigureAwait(false); _events = null; }
        await DrainPresentationAsync(token).ConfigureAwait(false);
        if (moved) await LoadCatalogAsync(token).ConfigureAwait(false);
        await SaveReferenceAsync(token).ConfigureAwait(false);
        Notify();
    }, cancellationToken);

    public Task SubmitAsync(string text, CancellationToken cancellationToken = default) => SubmitAsync(new TurnInlayPromptSubmission(text, []), cancellationToken);
    public Task SubmitActiveRunPromptAsync(TurnInlayPromptSubmission submission, CancellationToken cancellationToken = default) => SubmitNativePromptAsync(submission, false, cancellationToken);
    public Task SubmitAsync(TurnInlayPromptSubmission submission, CancellationToken cancellationToken = default) => SubmitNativePromptAsync(submission, true, cancellationToken);
    private Task SubmitNativePromptAsync(TurnInlayPromptSubmission submission, bool consumeContext, CancellationToken cancellationToken) => RunOperationAsync(async token =>
    {
        ArgumentNullException.ThrowIfNull(submission);
        if (!submission.HasContent) throw new ArgumentException("A prompt must have content.", nameof(submission));
        await EnsureSessionAsync(token).ConfigureAwait(false);
        await SelectAsync(submission.Model, submission.Variant, submission.Agent, token).ConfigureAwait(false);
        var id = CreateId("msg_"); // Allocate before admission; no optimistic assistant or successful terminal output.
        var body = PromptBody(submission);
        body["id"] = id; body["delivery"] = submission.Delivery == TurnInlayPromptDelivery.Queue ? "queue" : "steer";
        if (consumeContext) body["experimental"] = new JsonObject { ["consumeContext"] = true };
        await CommitContextRequestAsync(HttpMethod.Post, SessionPath("/prompt"), body, token).ConfigureAwait(false);
        await _events!.DrainAsync(_lifetime.Token).ConfigureAwait(false);
    }, cancellationToken);

    public Task CancelAsync(CancellationToken cancellationToken = default) => RunOperationAsync(async token =>
    {
        if (SessionId.Length == 0) return;
        var interrupted = await RequestAsync(HttpMethod.Post, SessionPath("/interrupt?resume=true"), null, token).ConfigureAwait(false);
        if (interrupted["interrupted"] is not JsonValue value || !value.TryGetValue<bool>(out _))
            throw new InvalidDataException("Native interrupt receipt is invalid.");
        await _events!.DrainAsync(token).ConfigureAwait(false);
    }, cancellationToken);

    public Task CancelPendingInputAsync(string id, CancellationToken cancellationToken = default) => RunOperationAsync(async token =>
    {
        await RequestAsync(HttpMethod.Delete, SessionPath("/inbox/" + Uri.EscapeDataString(id)), null, token).ConfigureAwait(false);
    }, cancellationToken);
    public Task SetPendingInputDeliveryAsync(string id, TurnInlayPromptDelivery delivery, CancellationToken cancellationToken = default) => RunOperationAsync(async token =>
    {
        await RequestAsync(HttpMethod.Patch, SessionPath("/inbox/" + Uri.EscapeDataString(id)), new { delivery = delivery == TurnInlayPromptDelivery.Queue ? "queue" : "steer" }, token).ConfigureAwait(false);
    }, cancellationToken);

    public Task RetryLastTurnAsync(CancellationToken cancellationToken = default) => RunOperationAsync(async token =>
    {
        if (IsBusy) throw new InvalidOperationException("Cannot retry a running execution.");
        if (!Messages.Any(message => message.AvailableActions.HasFlag(TurnInlayMessageActionAvailability.Retry)))
            throw new InvalidOperationException("The last turn has no failed execution to retry.");
        JsonObject prompt;
        lock (_sync) prompt = Copy(_native.OrderedMessages().LastOrDefault(m => String(m, "type") == "user") ?? throw new InvalidOperationException("No user turn to retry."));
        var id = String(prompt, "id")!;
        var (restored, _) = await RestoreNativePromptAsync(prompt, false, token).ConfigureAwait(false);
        await RequestAsync(HttpMethod.Post, SessionPath("/revert/stage"), new { messageID = id, files = true }, token).ConfigureAwait(false);
        var body = PromptBody(new(restored.Text, []) { Parts = restored.Parts });
        body["id"] = CreateId("msg_");
        body["delivery"] = "steer";
        await CommitContextRequestAsync(HttpMethod.Post, SessionPath("/prompt"), body, token).ConfigureAwait(false);
        await _events!.DrainAsync(token).ConfigureAwait(false);
    }, cancellationToken);

    private string SafeError(Exception error) => TurnInlaySidecarConnectionSecurity.RedactSensitiveText(error.Message, _lease?.Credentials) ?? "Native runtime failed.";

    private static readonly object IdGate = new();
    private static long _lastIdTime;
    private static int _idCounter;
    internal static string CreateId(string prefix)
    {
        lock (IdGate)
        {
            var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            if (now != _lastIdTime) { _lastIdTime = now; _idCounter = 0; }
            var timestamp = (now * 0x1000L + ++_idCounter) & 0xffffffffffffL;
            const string alphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";
            var suffix = new string(RandomNumberGenerator.GetBytes(14).Select(b => alphabet[b % alphabet.Length]).ToArray());
            return prefix + timestamp.ToString("x12") + suffix;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _lifetime.CancelAsync().ConfigureAwait(false);
        if (_reconnectTask is { } reconnect) await reconnect.ConfigureAwait(false);
        await _operations.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_disposed) return;
            lock (_sync) { _disposed = true; ++_generation; ClearChildTasks(); RetireSelectedRegion(); PublishState(); }
            Task[] discovery;
            lock (_sync) discovery = _discoveryReads.ToArray();
            // Lifetime cancellation above retires reads; drain before disposing their client.
            try { await Task.WhenAll(discovery).ConfigureAwait(false); }
            catch { /* Individual callers observe read failures/cancellation. */ }
            await DrainPresentationAsync().ConfigureAwait(false);
            await ReleaseTransportAsync().ConfigureAwait(false);
            lock (_sync) { foreach (var observer in _observers) observer.Lane.Stop(); _observers.Clear(); }
        }
        finally { _operations.Release(); }
    }

    private async Task ReleaseTransportAsync()
    {
        if (_events is not null) { await _events.DisposeAsync().ConfigureAwait(false); _events = null; }
        if (_catalogEvents is not null) { await _catalogEvents.DisposeAsync().ConfigureAwait(false); _catalogEvents = null; }
        if (_ownsHub && _hub is not null) await _hub.DisposeAsync().ConfigureAwait(false);
        _hub = null;
        _client?.Dispose(); _client = null;
        if (_lease is not null) { await _lease.DisposeAsync().ConfigureAwait(false); _lease = null; }
    }
}
