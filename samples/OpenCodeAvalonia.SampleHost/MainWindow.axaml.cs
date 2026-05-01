using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using OpenCodeAvalonia.Controls;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.SampleHost;

public partial class MainWindow : Window
{
    private const int MaxDebugEntries = 300;
    private const long DefaultContextBytes = 800_000;
    private const long MaximumContextBytes = 10_000_000;

    private readonly ObservableCollection<string> _debugEntries = new();
    private readonly bool _autoStartEnabled;
    private readonly OpenCodeModelSelection? _startupModel;
    private readonly SampleHostDiagnosticsSettings _diagnosticsSettings;
    private readonly DateTimeOffset _startedAtUtc = DateTimeOffset.UtcNow;
    private readonly TextBox _workspacePathBox;
    private readonly TextBox _storageRootBox;
    private readonly TextBox _contextBytesBox;
    private readonly CheckBox _autosaveCheckBox;
    private readonly CheckBox _hostDialogRoutingCheckBox;
    private readonly TextBlock _sampleStatusText;
    private readonly TextBlock _navigationStatusText;
    private readonly Button _startButton;
    private readonly Button _resetButton;
    private readonly Button _backButton;
    private readonly Button _appendVisibleContextButton;
    private readonly Button _copyDiagnosticsButton;
    private readonly ListBox _debugLogList;
    private readonly Stack<string> _navigationBackStack = new();
    private SampleHostDiagnosticsServer? _diagnosticsServer;
    private string? _activeSessionId;
    private bool _shutdownStarted;
    private bool _closeAfterShutdown;

    public MainWindow()
        : this(SampleHostSettings.CreateDefault())
    {
    }

    public MainWindow(SampleHostSettings settings)
    {
        InitializeComponent();
        _autoStartEnabled = settings.AutoStartEnabled;
        _startupModel = settings.PreferredModel;
        _diagnosticsSettings = settings.Diagnostics;

        ControlSurface = this.FindControl<OpenCodeControl>("OpenCodeSurface") ?? throw new InvalidOperationException("OpenCodeSurface was not found.");
        _workspacePathBox = this.FindControl<TextBox>("WorkspacePathBox") ?? throw new InvalidOperationException("WorkspacePathBox was not found.");
        _storageRootBox = this.FindControl<TextBox>("StorageRootBox") ?? throw new InvalidOperationException("StorageRootBox was not found.");
        _contextBytesBox = this.FindControl<TextBox>("ContextBytesBox") ?? throw new InvalidOperationException("ContextBytesBox was not found.");
        _autosaveCheckBox = this.FindControl<CheckBox>("AutosaveCheckBox") ?? throw new InvalidOperationException("AutosaveCheckBox was not found.");
        _hostDialogRoutingCheckBox = this.FindControl<CheckBox>("HostDialogRoutingCheckBox") ?? throw new InvalidOperationException("HostDialogRoutingCheckBox was not found.");
        _sampleStatusText = this.FindControl<TextBlock>("SampleStatusText") ?? throw new InvalidOperationException("SampleStatusText was not found.");
        _navigationStatusText = this.FindControl<TextBlock>("NavigationStatusText") ?? throw new InvalidOperationException("NavigationStatusText was not found.");
        _startButton = this.FindControl<Button>("StartButton") ?? throw new InvalidOperationException("StartButton was not found.");
        _resetButton = this.FindControl<Button>("ResetButton") ?? throw new InvalidOperationException("ResetButton was not found.");
        _backButton = this.FindControl<Button>("BackButton") ?? throw new InvalidOperationException("BackButton was not found.");
        _appendVisibleContextButton = this.FindControl<Button>("AppendVisibleContextButton") ?? throw new InvalidOperationException("AppendVisibleContextButton was not found.");
        _copyDiagnosticsButton = this.FindControl<Button>("CopyDiagnosticsButton") ?? throw new InvalidOperationException("CopyDiagnosticsButton was not found.");
        _debugLogList = this.FindControl<ListBox>("DebugLogList") ?? throw new InvalidOperationException("DebugLogList was not found.");

        HostBridge = new SampleHostBridge(() => this, AppendDebugEntry);
        ControlSurface.HostBridge = HostBridge;
        ControlSurface.PlaceholderText = "Type a smoke-test prompt for the active workspace";

        _workspacePathBox.Text = settings.WorkspacePath;
        _storageRootBox.Text = settings.StorageRoot;
        ContextByteCount = DefaultContextBytes;
        _autosaveCheckBox.IsChecked = settings.AutosaveEnabled;
        _hostDialogRoutingCheckBox.IsChecked = false;
        _debugLogList.ItemsSource = _debugEntries;
        _resetButton.IsEnabled = false;
        _backButton.IsEnabled = false;

        WireControlEvents();
        Opened += OnOpened;
        Closing += OnClosing;
        AppendDebugEntry(_autoStartEnabled ? "sample host initialized; auto-start pending" : "sample host initialized; auto-start disabled");
        AppendDebugEntry(_diagnosticsSettings.HttpEnabled ? "diagnostics HTTP start pending" : "diagnostics HTTP disabled");
    }

    public OpenCodeControl ControlSurface { get; }

    public SampleHostBridge HostBridge { get; }

    public IReadOnlyList<string> DebugLogEntries => _debugEntries;

    public string WorkspacePath
    {
        get => _workspacePathBox.Text ?? string.Empty;
        set => _workspacePathBox.Text = value;
    }

    public string StorageRoot
    {
        get => _storageRootBox.Text ?? string.Empty;
        set => _storageRootBox.Text = value;
    }

    public bool AutosaveEnabled
    {
        get => _autosaveCheckBox.IsChecked == true;
        set => _autosaveCheckBox.IsChecked = value;
    }

    public bool HostDialogRoutingEnabled
    {
        get => _hostDialogRoutingCheckBox.IsChecked == true;
        set => _hostDialogRoutingCheckBox.IsChecked = value;
    }

    public long ContextByteCount
    {
        get => TryParseContextByteCount(out var byteCount, out _) ? byteCount : 0;
        set => _contextBytesBox.Text = value.ToString("N0", CultureInfo.InvariantCulture);
    }

    public bool TryConfigureControlForStart(out string? errorMessage, string? existingSessionId = null)
    {
        if (!TryCreatePendingConfiguration(out var pendingConfiguration, out errorMessage, existingSessionId))
        {
            return false;
        }

        ApplyPendingConfiguration(pendingConfiguration!);
        return true;
    }

    private bool TryCreatePendingConfiguration(out PendingControlConfiguration? pendingConfiguration, out string? errorMessage, string? existingSessionId = null)
    {
        pendingConfiguration = null;
        errorMessage = null;

        string workspacePath;
        try
        {
            workspacePath = NormalizePath(WorkspacePath);
        }
        catch (Exception ex)
        {
            errorMessage = $"Workspace path is invalid: {ex.Message}";
            return false;
        }

        if (string.IsNullOrWhiteSpace(workspacePath) || !Directory.Exists(workspacePath))
        {
            errorMessage = "Workspace path must be an existing directory.";
            return false;
        }

        var runtimeConfiguration = new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspacePath,
            ExistingSessionId = string.IsNullOrWhiteSpace(existingSessionId) ? null : existingSessionId.Trim(),
            PreferredModel = _startupModel,
        };

        string? storageRoot = null;
        var persistenceOptions = OpenCodePersistenceOptions.Disabled;
        if (AutosaveEnabled)
        {
            try
            {
                storageRoot = NormalizePath(StorageRoot);
                Directory.CreateDirectory(storageRoot);
            }
            catch (Exception ex)
            {
                errorMessage = $"Storage root is invalid: {ex.Message}";
                return false;
            }

            persistenceOptions = new OpenCodePersistenceOptions
            {
                Enabled = true,
                AutosaveEnabled = true,
                MaxAutosaveSnapshots = 1,
            };
        }

        pendingConfiguration = new PendingControlConfiguration(
            runtimeConfiguration,
            storageRoot,
            persistenceOptions,
            HostDialogRoutingEnabled);
        return true;
    }

    private void ApplyPendingConfiguration(PendingControlConfiguration pendingConfiguration)
    {
        ControlSurface.RuntimeConfiguration = pendingConfiguration.RuntimeConfiguration;
        ControlSurface.StorageRoot = pendingConfiguration.StorageRoot;
        ControlSurface.PersistenceOptions = pendingConfiguration.PersistenceOptions;
        ControlSurface.HostBridge = HostBridge;
        ControlSurface.RoutePendingRequestsToHostBridge = pendingConfiguration.RoutePendingRequestsToHostBridge;
        ControlSurface.AllowUserInput = true;
        ControlSurface.HeaderTitle = null;
        ControlSurface.PlaceholderText = "Type a smoke-test prompt for the active workspace";
        WorkspacePath = pendingConfiguration.RuntimeConfiguration.WorkspacePath;
        if (!string.IsNullOrWhiteSpace(pendingConfiguration.StorageRoot))
        {
            StorageRoot = pendingConfiguration.StorageRoot;
        }
    }

    private async void OnOpened(object? sender, EventArgs e)
    {
        Opened -= OnOpened;
        if (!_autoStartEnabled)
        {
            await StartDiagnosticsServerIfEnabledAsync();
            SetSampleStatus("Idle. Choose an existing workspace, then use Start / Restart to start the embedded control.");
            return;
        }

        await StartDiagnosticsServerIfEnabledAsync();
        await StartFromPendingConfigurationAsync("Auto-starting built-in runtime path...", "auto-start");
    }

    private async void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_closeAfterShutdown)
        {
            Closing -= OnClosing;
            return;
        }

        e.Cancel = true;
        if (_shutdownStarted)
        {
            return;
        }

        _shutdownStarted = true;
        SetConfigurationEnabled(false);
        _startButton.IsEnabled = false;
        _resetButton.IsEnabled = false;
        _backButton.IsEnabled = false;
        _appendVisibleContextButton.IsEnabled = false;
        _copyDiagnosticsButton.IsEnabled = false;
        SetSampleStatus("Shutting down control...");
        AppendDebugEntry("host close requested; shutting down control");

        try
        {
            await ShutdownControlAsync();
            if (_diagnosticsServer is not null)
            {
                await _diagnosticsServer.StopAsync();
            }
            AppendDebugEntry("host close shutdown completed");
        }
        catch (Exception ex)
        {
            AppendDebugEntry($"host close shutdown failed: {ex.Message}");
        }
        finally
        {
            _closeAfterShutdown = true;
            Close();
        }
    }

    private async void OnRestartClick(object? sender, RoutedEventArgs e)
    {
        if (!TryCreatePendingConfiguration(out var pendingConfiguration, out var errorMessage))
        {
            SetSampleStatus(errorMessage ?? "Sample configuration is invalid.");
            AppendDebugEntry(errorMessage ?? "sample configuration rejected");
            return;
        }

        SetConfigurationEnabled(false);
        _startButton.IsEnabled = false;
        _resetButton.IsEnabled = false;
        SetSampleStatus("Restarting control with pending sample configuration...");
        AppendDebugEntry($"restart requested for workspace '{pendingConfiguration!.RuntimeConfiguration.WorkspacePath}' with model '{pendingConfiguration.RuntimeConfiguration.PreferredModel}'");

        try
        {
            await ResetControlAsync();
            _activeSessionId = null;
            _navigationBackStack.Clear();
            ApplyPendingConfiguration(pendingConfiguration);
            await StartControlAsync();
            _activeSessionId = ControlSurface.ActiveSessionId;
            UpdateNavigationStatus();
            SetSampleStatus("Control restarted. The first prompt, slash command, or shell command creates the OpenCode session if needed.");
            AppendDebugEntry(_activeSessionId is null ? "control restart completed without an active session" : $"control restart attached active session: {_activeSessionId}");
            SetConfigurationEnabled(true);
            _startButton.IsEnabled = true;
            _resetButton.IsEnabled = true;
        }
        catch (Exception ex)
        {
            SetConfigurationEnabled(true);
            _startButton.IsEnabled = true;
            _resetButton.IsEnabled = true;
            SetSampleStatus($"Start failed: {ex.Message}");
            AppendDebugEntry($"start failed: {ex.Message}");
        }
    }

    private async void OnResetClick(object? sender, RoutedEventArgs e)
    {
        SetConfigurationEnabled(false);
        _startButton.IsEnabled = false;
        _resetButton.IsEnabled = false;
        SetSampleStatus("Resetting control...");
        AppendDebugEntry("reset requested by sample host");

        try
        {
            await ResetControlAsync();
            _activeSessionId = null;
            _navigationBackStack.Clear();
            UpdateNavigationStatus();
            SetConfigurationEnabled(true);
            _startButton.IsEnabled = true;
            ControlSurface.HeaderTitle = null;
            ControlSurface.PlaceholderText = "Type a smoke-test prompt for the active workspace";
            SetSampleStatus("Reset complete. Adjust sample settings and use Start / Restart to start again.");
            AppendDebugEntry("control reset completed");
        }
        catch (Exception ex)
        {
            SetConfigurationEnabled(true);
            _startButton.IsEnabled = true;
            _resetButton.IsEnabled = true;
            SetSampleStatus($"Reset failed: {ex.Message}");
            AppendDebugEntry($"reset failed: {ex.Message}");
        }
    }

    private void OnClearLogClick(object? sender, RoutedEventArgs e)
    {
        _debugEntries.Clear();
        AppendDebugEntry("debug log cleared");
    }

    private async void OnCopyDiagnosticsClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            var request = new SampleHostDiagnosticsRequest(
                "/debug/diagnostic-snapshot",
                IncludeText: true,
                MaxTextChars: 240,
                IncludeToolInputs: false,
                IncludePaths: false,
                IncludeRawPayload: false,
                HistoryLimit: 300,
                DebugLogLimit: 300);
            var snapshot = await CaptureDiagnosticsAsync(request, CancellationToken.None);
            var json = JsonSerializer.Serialize(snapshot, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true });
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard is null)
            {
                SetSampleStatus("Clipboard is unavailable; diagnostics JSON was not copied.");
                AppendDebugEntry("diagnostics copy failed: clipboard unavailable");
                return;
            }

            await clipboard.SetTextAsync(json);
            SetSampleStatus("Redacted diagnostic JSON copied to clipboard with bounded message text previews and no paths, tool inputs, raw payloads, or bearer token.");
            AppendDebugEntry("redacted diagnostic JSON copied to clipboard with bounded text previews");
        }
        catch (Exception ex)
        {
            SetSampleStatus($"Diagnostic copy failed: {ex.Message}");
            AppendDebugEntry($"diagnostics copy failed: {ex.Message}");
        }
    }

    private async void OnAppendVisibleContextClick(object? sender, RoutedEventArgs e)
    {
        if (!TryParseContextByteCount(out var byteCount, out var errorMessage))
        {
            SetSampleStatus(errorMessage ?? "Context byte count is invalid.");
            AppendDebugEntry(errorMessage ?? "visible context append rejected");
            return;
        }

        SetConfigurationEnabled(false);
        _startButton.IsEnabled = false;
        _resetButton.IsEnabled = false;
        _appendVisibleContextButton.IsEnabled = false;
        SetSampleStatus($"Appending {FormatByteCount(byteCount)} of visible generated context to conversation history...");
        AppendDebugEntry($"visible context append requested: bytes={byteCount.ToString(CultureInfo.InvariantCulture)}");

        try
        {
            var payload = BuildContextPayload(byteCount);
            var visibleContext = new OpenCodeVisibleContext(payload)
            {
                Label = $"Sample host generated context ({FormatByteCount(byteCount)})",
            };
            await AppendVisibleContextWithStartupFallbackAsync(visibleContext);
            RefreshActiveSessionIdFromControl();
            ControlSurface.FocusComposer();
            SetSampleStatus($"Appended {FormatByteCount(byteCount)} as visible conversation history. No assistant run was started; type and send manually inside the control.");
            AppendDebugEntry($"visible context appended: bytes={byteCount.ToString(CultureInfo.InvariantCulture)}; no assistant run started");
            _resetButton.IsEnabled = true;
        }
        catch (NotSupportedException ex)
        {
            SetSampleStatus($"Visible context history is not supported by the active OpenCode sidecar. No prompt was submitted. {ex.Message}");
            AppendDebugEntry($"visible context append failed: {ex.Message}");
        }
        catch (Exception ex)
        {
            SetSampleStatus($"Visible context append failed: {ex.Message}");
            AppendDebugEntry($"visible context append failed: {ex.Message}");
        }
        finally
        {
            SetConfigurationEnabled(true);
            _startButton.IsEnabled = true;
            _appendVisibleContextButton.IsEnabled = true;
        }
    }

    private async Task AppendVisibleContextWithStartupFallbackAsync(OpenCodeVisibleContext visibleContext)
    {
        try
        {
            await ControlSurface.AppendVisibleContextAsync(visibleContext);
            return;
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("no active session", StringComparison.OrdinalIgnoreCase))
        {
        }

        if (!TryCreatePendingConfiguration(out var pendingConfiguration, out var errorMessage))
        {
            throw new InvalidOperationException(errorMessage ?? "Sample configuration is invalid.");
        }

        ApplyPendingConfiguration(pendingConfiguration!);
        await StartControlAsync();
        await ControlSurface.AppendVisibleContextAsync(visibleContext);
    }

    private async void OnBackClick(object? sender, RoutedEventArgs e)
    {
        if (_navigationBackStack.Count == 0)
        {
            return;
        }

        await NavigateToExistingSessionAsync(_navigationBackStack.Pop(), pushCurrent: false);
    }

    private void WireControlEvents()
    {
        ControlSurface.SessionStateChanged += (_, args) =>
        {
            RefreshActiveSessionIdFromControl();
            SetSampleStatus($"Control state: {args.State} - {args.StatusText}");
            AppendDebugEntry($"state: {args.State} - {args.StatusText}");
        };
        ControlSurface.PromptSubmitted += (_, text) =>
        {
            RefreshActiveSessionIdFromControl();
            AppendDebugEntry($"prompt submitted: {TrimForLog(text)}");
        };
        ControlSurface.CancelRequested += (_, _) => AppendDebugEntry("cancel requested");
        ControlSurface.ErrorRaised += (_, args) =>
        {
            SetSampleStatus($"Control error: {args.Message}");
            AppendDebugEntry($"control error: {args.Message}");
        };
        ControlSurface.ApprovalRequested += (_, args) =>
        {
            var requestId = args.Approval?.RequestId ?? args.Question?.RequestId ?? "unknown";
            var kind = args.Approval is not null ? "approval" : "question";
            AppendDebugEntry($"{kind} requested: {requestId}; hostBridge={args.HandledByHostBridge}");
        };
        ControlSurface.ExternalOpenRequested += (_, args) =>
            AppendDebugEntry($"external open requested: {args.Request.Kind} {args.Request.Target}{FormatExternalOpenContext(args.Request)}; hostBridge={args.HandledByHostBridge}");
        ControlSurface.MessageInvoked += (_, args) =>
            AppendDebugEntry($"message action: {args.Action} on {args.MessageId}");
        ControlSurface.SessionNavigationRequested += async (_, args) =>
        {
            AppendDebugEntry($"navigation requested: {args.Request.Direction} {args.Request.Target.SessionId}");
            await NavigateToExistingSessionAsync(args.Request.Target.SessionId, pushCurrent: true);
        };
    }

    protected async Task NavigateToExistingSessionAsync(string sessionId, bool pushCurrent)
    {
        if (string.IsNullOrWhiteSpace(sessionId))
        {
            return;
        }

        if (pushCurrent && !string.IsNullOrWhiteSpace(_activeSessionId))
        {
            _navigationBackStack.Push(_activeSessionId);
        }

        SetConfigurationEnabled(false);
        _startButton.IsEnabled = false;
        _resetButton.IsEnabled = false;
        _backButton.IsEnabled = false;
        SetSampleStatus($"Opening existing session {sessionId}...");

        try
        {
            await ResetControlForNavigationAsync();
            if (!TryConfigureControlForStart(out var errorMessage, sessionId))
            {
                throw new InvalidOperationException(errorMessage ?? "Sample configuration is invalid.");
            }

            await StartControlForNavigationAsync();
            _activeSessionId = sessionId;
            SetSampleStatus($"Opened existing session {sessionId}.");
            AppendDebugEntry($"opened existing session: {sessionId}");
        }
        catch (Exception ex)
        {
            SetSampleStatus($"Navigation failed: {ex.Message}");
            AppendDebugEntry($"navigation failed: {ex.Message}");
        }
        finally
        {
            SetConfigurationEnabled(true);
            _resetButton.IsEnabled = true;
            UpdateNavigationStatus();
        }
    }

    private void SetConfigurationEnabled(bool enabled)
    {
        _workspacePathBox.IsEnabled = enabled;
        _storageRootBox.IsEnabled = enabled;
        _contextBytesBox.IsEnabled = enabled;
        _autosaveCheckBox.IsEnabled = enabled;
        _hostDialogRoutingCheckBox.IsEnabled = enabled;
        _appendVisibleContextButton.IsEnabled = enabled;
        _backButton.IsEnabled = enabled && _activeSessionId is not null && _navigationBackStack.Count > 0;
    }

    private async Task StartDiagnosticsServerIfEnabledAsync()
    {
        if (!_diagnosticsSettings.HttpEnabled || _diagnosticsServer is not null)
        {
            return;
        }

        try
        {
            _diagnosticsServer = new SampleHostDiagnosticsServer(_diagnosticsSettings, CaptureDiagnosticsAsync, AppendDebugEntry);
            await _diagnosticsServer.StartAsync();
        }
        catch (Exception ex)
        {
            AppendDebugEntry($"diagnostics HTTP start failed: {ex.Message}");
        }
    }

    internal async Task<SampleHostDiagnosticSnapshot> CaptureDiagnosticsAsync(
        SampleHostDiagnosticsRequest request,
        CancellationToken cancellationToken)
    {
        var control = await ControlSurface.ExportDiagnosticSnapshotAsync(request.ToControlOptions(), cancellationToken);
        var hostState = await Dispatcher.UIThread.InvokeAsync(() => CaptureHostState(request));
        var endpoint = _diagnosticsServer?.Endpoint;
        var redaction = new SampleHostDiagnosticsRedaction(
            request.IncludeText,
            request.MaxTextChars,
            request.IncludeToolInputs,
            request.IncludePaths,
            request.IncludeRawPayload);
        return new SampleHostDiagnosticSnapshot(
            new SampleHostDiagnosticsHealth(
                "OpenCodeAvalonia.SampleHost.Diagnostics",
                typeof(MainWindow).Assembly.GetName().Version?.ToString() ?? "0.0.0",
                _startedAtUtc,
                _activeSessionId,
                Environment.ProcessId,
                ReadOnly: true),
            new SampleHostDiagnosticsConfig(
                _diagnosticsSettings.HttpEnabled,
                "127.0.0.1",
                endpoint?.Port ?? _diagnosticsSettings.Port,
                string.IsNullOrWhiteSpace(_diagnosticsSettings.Token) ? "generated-per-process" : "provided",
                [
                    "/debug/health",
                    "/debug/config",
                    "/debug/sample-host",
                    "/debug/session",
                    "/debug/messages",
                    "/debug/work-boundaries",
                    "/debug/projection",
                    "/debug/events",
                    "/debug/diagnostic-snapshot",
                ],
                redaction),
            hostState,
            control,
            redaction);
    }

    private SampleHostDiagnosticsState CaptureHostState(SampleHostDiagnosticsRequest request)
    {
        return new SampleHostDiagnosticsState(
            _activeSessionId,
            ControlSurface.ActiveSessionId,
            request.IncludePaths ? WorkspacePath : null,
            !request.IncludePaths,
            request.IncludePaths ? StorageRoot : null,
            !request.IncludePaths,
            AutosaveEnabled,
            HostDialogRoutingEnabled,
            ContextByteCount,
            _navigationBackStack.Count,
            _sampleStatusText.Text,
            _navigationStatusText.Text,
            RedactDiagnosticLogEntries(
                _debugEntries,
                _diagnosticsServer?.Token ?? _diagnosticsSettings.Token,
                request.DebugLogLimit,
                request.IncludePaths,
                WorkspacePath,
                StorageRoot));
    }

    internal static IReadOnlyList<string> RedactDiagnosticLogEntries(
        IEnumerable<string> entries,
        string? diagnosticsToken,
        int limit,
        bool includePaths = true,
        params string?[] knownPaths)
    {
        var boundedLimit = Math.Clamp(limit, 0, 300);
        return entries
            .Take(boundedLimit)
            .Select(entry => RedactDiagnosticLogEntry(entry, diagnosticsToken, includePaths, knownPaths))
            .ToArray();
    }

    private static string RedactDiagnosticLogEntry(string entry, string? diagnosticsToken, bool includePaths, IReadOnlyList<string?> knownPaths)
    {
        var redacted = string.IsNullOrWhiteSpace(diagnosticsToken)
            ? entry
            : entry.Replace(diagnosticsToken, "[diagnostics-token-redacted]", StringComparison.Ordinal);
        if (includePaths)
        {
            return redacted;
        }

        foreach (var knownPath in knownPaths)
        {
            if (!string.IsNullOrWhiteSpace(knownPath))
            {
                redacted = redacted.Replace(knownPath, "[path-redacted]", StringComparison.OrdinalIgnoreCase);
            }
        }

        redacted = RedactDelimitedExternalOpenTarget(redacted, "external open requested: ", "; hostBridge=");
        redacted = RedactBridgeExternalOpenTarget(redacted);

        return redacted;
    }

    private static string RedactDelimitedExternalOpenTarget(string entry, string prefix, string targetSuffix)
    {
        var externalStart = entry.IndexOf(prefix, StringComparison.Ordinal);
        if (externalStart >= 0)
        {
            var targetStart = externalStart + prefix.Length;
            var targetEnd = entry.IndexOf(targetSuffix, targetStart, StringComparison.Ordinal);
            if (targetEnd > targetStart)
            {
                return entry[..targetStart] + "[external-open-target-redacted]" + entry[targetEnd..];
            }
        }

        return entry;
    }

    private static string RedactBridgeExternalOpenTarget(string entry)
    {
        const string bridgePrefix = "bridge external open: ";
        var bridgeStart = entry.IndexOf(bridgePrefix, StringComparison.Ordinal);
        if (bridgeStart < 0)
        {
            return entry;
        }

        var kindStart = bridgeStart + bridgePrefix.Length;
        var targetStart = entry.IndexOf(' ', kindStart);
        if (targetStart < 0 || targetStart >= entry.Length - 1)
        {
            return entry;
        }

        targetStart++;
        var targetEnd = FindBridgeExternalOpenContextStart(entry, targetStart);
        return entry[..targetStart] + "[external-open-target-redacted]" + entry[targetEnd..];
    }

    private static int FindBridgeExternalOpenContextStart(string entry, int targetStart)
    {
        var contextStart = entry.Length;
        foreach (var marker in new[] { " (source=", " (session=", " (message=", " (part=", " (tool=", " (context=" })
        {
            var markerStart = entry.IndexOf(marker, targetStart, StringComparison.Ordinal);
            if (markerStart >= 0 && markerStart < contextStart)
            {
                contextStart = markerStart;
            }
        }

        return contextStart;
    }

    private void UpdateNavigationStatus()
    {
        _navigationStatusText.Text = string.IsNullOrWhiteSpace(_activeSessionId)
            ? "Host-owned navigation: runtime ready; no active session yet"
            : $"Host-owned navigation: active {_activeSessionId}, back stack {_navigationBackStack.Count}";
        _backButton.IsEnabled = _activeSessionId is not null && _navigationBackStack.Count > 0;
    }

    private void RefreshActiveSessionIdFromControl()
    {
        var activeSessionId = ControlSurface.ActiveSessionId;
        if (string.IsNullOrWhiteSpace(activeSessionId) || string.Equals(_activeSessionId, activeSessionId, StringComparison.Ordinal))
        {
            return;
        }

        _activeSessionId = activeSessionId;
        UpdateNavigationStatus();
        AppendDebugEntry($"active session created: {activeSessionId}");
    }

    private void SetSampleStatus(string message)
    {
        _sampleStatusText.Text = message;
    }

    private void AppendDebugEntry(string message)
    {
        var line = $"{DateTimeOffset.Now:HH:mm:ss} {message}";
        if (Dispatcher.UIThread.CheckAccess())
        {
            AddDebugEntry(line);
            return;
        }

        Dispatcher.UIThread.Post(() => AddDebugEntry(line));
    }

    protected virtual Task ResetControlForNavigationAsync()
    {
        return ResetControlAsync();
    }

    protected virtual Task StartControlForNavigationAsync()
    {
        return StartControlAsync();
    }

    protected virtual Task ResetControlAsync()
    {
        return ControlSurface.ResetAsync();
    }

    protected virtual Task StartControlAsync()
    {
        return ControlSurface.StartAsync();
    }

    protected virtual Task ShutdownControlAsync()
    {
        return ControlSurface.ShutdownAsync();
    }

    private async Task StartFromPendingConfigurationAsync(string statusMessage, string logPrefix, string? existingSessionId = null)
    {
        if (!TryCreatePendingConfiguration(out var pendingConfiguration, out var errorMessage, existingSessionId))
        {
            SetSampleStatus(errorMessage ?? "Sample configuration is invalid.");
            AppendDebugEntry(errorMessage ?? $"{logPrefix} configuration rejected");
            return;
        }

        SetConfigurationEnabled(false);
        _startButton.IsEnabled = false;
        _resetButton.IsEnabled = false;
        SetSampleStatus(statusMessage);
        AppendDebugEntry($"{logPrefix} initializing control for workspace '{pendingConfiguration!.RuntimeConfiguration.WorkspacePath}' with model '{pendingConfiguration.RuntimeConfiguration.PreferredModel}'");

        try
        {
            ApplyPendingConfiguration(pendingConfiguration);
            await StartControlAsync();
            _activeSessionId = ControlSurface.ActiveSessionId;
            UpdateNavigationStatus();
            SetSampleStatus("Control initialized. The first prompt, slash command, or shell command creates the OpenCode session.");
            AppendDebugEntry(_activeSessionId is null ? $"{logPrefix} completed without an active session" : $"{logPrefix} attached active session: {_activeSessionId}");
            SetConfigurationEnabled(true);
            _startButton.IsEnabled = true;
            _resetButton.IsEnabled = true;
        }
        catch (Exception ex)
        {
            SetConfigurationEnabled(true);
            _startButton.IsEnabled = true;
            _resetButton.IsEnabled = true;
            SetSampleStatus($"Start failed: {ex.Message}");
            AppendDebugEntry($"{logPrefix} failed: {ex.Message}");
        }
    }

    private bool TryParseContextByteCount(out long byteCount, out string? errorMessage)
    {
        byteCount = 0;
        errorMessage = null;
        var text = (_contextBytesBox.Text ?? string.Empty).Trim().Replace(",", string.Empty, StringComparison.Ordinal);
        if (!long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out byteCount))
        {
            errorMessage = "Context byte count must be a whole number.";
            return false;
        }

        if (byteCount is < 1 or > MaximumContextBytes)
        {
            errorMessage = $"Context byte count must be between 1 and {MaximumContextBytes.ToString("N0", CultureInfo.InvariantCulture)}.";
            return false;
        }

        return true;
    }

    private static string FormatByteCount(long byteCount)
    {
        return byteCount.ToString("N0", CultureInfo.InvariantCulture) + " bytes";
    }

    private static string BuildContextPayload(long byteCount)
    {
        var targetLength = checked((int)byteCount);
        var builder = new StringBuilder(targetLength);
        AppendUntilTarget(builder, targetLength, $"[sample-host generated ASCII context payload: {byteCount.ToString("N0", CultureInfo.InvariantCulture)} bytes; visible conversation history context for the next manual prompt]\n");

        var lineNumber = 1;
        while (builder.Length < targetLength)
        {
            AppendUntilTarget(
                builder,
                targetLength,
                $"context-fill-{lineNumber.ToString("D8", CultureInfo.InvariantCulture)}: abcdefghijklmnopqrstuvwxyz 0123456789 repeated visible conversation-history pressure bytes for the next manual prompt.\n");
            lineNumber++;
        }

        return builder.ToString();
    }

    private static void AppendUntilTarget(StringBuilder builder, int targetLength, string text)
    {
        var remaining = targetLength - builder.Length;
        if (remaining <= 0)
        {
            return;
        }

        builder.Append(text.AsSpan(0, Math.Min(remaining, text.Length)));
    }

    private static string FormatExternalOpenContext(OpenCodeExternalOpenRequest request)
    {
        var parts = new[]
            {
                string.IsNullOrWhiteSpace(request.SourceSurface) ? null : $"source={request.SourceSurface}",
                string.IsNullOrWhiteSpace(request.SessionId) ? null : $"session={request.SessionId}",
                string.IsNullOrWhiteSpace(request.MessageId) ? null : $"message={request.MessageId}",
                string.IsNullOrWhiteSpace(request.MessagePartId) ? null : $"part={request.MessagePartId}",
                string.IsNullOrWhiteSpace(request.ToolCallId) ? null : $"tool={request.ToolCallId}",
                string.IsNullOrWhiteSpace(request.DisplayContext) ? null : $"context={request.DisplayContext}",
            }
            .Where(part => part is not null)
            .ToArray();

        return parts.Length == 0 ? string.Empty : $" ({string.Join(", ", parts)})";
    }

    private void AddDebugEntry(string line)
    {
        _debugEntries.Insert(0, line);
        while (_debugEntries.Count > MaxDebugEntries)
        {
            _debugEntries.RemoveAt(_debugEntries.Count - 1);
        }
    }

    private static string NormalizePath(string path)
    {
        path = (path ?? string.Empty).Trim().Trim('"');
        if (path.StartsWith("~", StringComparison.Ordinal))
        {
            var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            path = Path.Combine(profile, path[1..].TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        }

        return Path.GetFullPath(path);
    }

    private static string TrimForLog(string text)
    {
        text = text.ReplaceLineEndings(" ").Trim();
        return text.Length <= 120 ? text : text[..117] + "...";
    }

    private sealed record PendingControlConfiguration(
        OpenCodeRuntimeConfiguration RuntimeConfiguration,
        string? StorageRoot,
        OpenCodePersistenceOptions PersistenceOptions,
        bool RoutePendingRequestsToHostBridge);
}
