using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Avalonia.VisualTree;
using OpenCodeAvalonia.Controls;
using OpenCodeAvalonia.Core;
using OpenCodeAvalonia.Runtime;
using OpenCodeAvalonia.SampleHostCommon;

namespace OpenCodeAvalonia.DebugHost;

public partial class MainWindow : Window
{
    private const int MaxDebugEntries = 300;
    private const string StreamDiagnosticsEnvironmentVariable = "OPENCODE_AVALONIA_STREAM_DIAGNOSTICS";
    private const long DefaultContextBytes = 800_000;
    private const long MaximumContextBytes = 10_000_000;
    private const string DefaultManagedWslDistro = "Ubuntu";

    private readonly ObservableCollection<string> _debugEntries = new();
    private readonly List<DebugHostDebugLogEntry> _structuredDebugEntries = new();
    private readonly IManagedWslWorkspacePickerService _managedWslWorkspaceService;
    private readonly bool _autoStartEnabled;
    private readonly OpenCodeModelSelection? _startupModel;
    private readonly DebugHostDiagnosticsSettings _diagnosticsSettings;
    private readonly OpenCodeTaskTruthDiagnosticTokenMap _taskTruthTokens = new();
    private readonly string? _previousStreamDiagnosticsEnvironment;
    private readonly DateTimeOffset _startedAtUtc = DateTimeOffset.UtcNow;
    private readonly TextBox _workspacePathBox;
    private readonly ComboBox _targetSelector;
    private readonly ManagedWslWorkspacePicker _managedWslPicker;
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
    private readonly Button _runRemountProbeButton;
    private readonly Button _copyDiagnosticsButton;
    private readonly Button _copyTaskTruthJsonButton;
    private readonly ListBox _debugLogList;
    private readonly Stack<string> _navigationBackStack = new();
    private DebugHostDiagnosticsServer? _diagnosticsServer;
    private string? _activeSessionId;
    private DebugControlStartupState _controlStartupState = DebugControlStartupState.Unstarted;
    private bool _shutdownStarted;
    private bool _closeAfterShutdown;
    private bool _configurationEnabled = true;
    private bool _remountProbeRunning;

    public MainWindow()
        : this(DebugHostSettings.CreateDefault())
    {
    }

    public MainWindow(DebugHostSettings settings)
        : this(settings, new DefaultManagedWslWorkspacePickerService())
    {
    }

    internal MainWindow(DebugHostSettings settings, IManagedWslWorkspacePickerService managedWslWorkspaceService)
    {
        _managedWslWorkspaceService = managedWslWorkspaceService;
        InitializeComponent();
        _autoStartEnabled = settings.AutoStartEnabled;
        _startupModel = settings.PreferredModel;
        _diagnosticsSettings = settings.Diagnostics;
        _previousStreamDiagnosticsEnvironment = Environment.GetEnvironmentVariable(StreamDiagnosticsEnvironmentVariable);
        if (_diagnosticsSettings.HttpEnabled)
        {
            Environment.SetEnvironmentVariable(StreamDiagnosticsEnvironmentVariable, "1");
        }

        ControlSurface = this.FindControl<OpenCodeControl>("OpenCodeSurface") ?? throw new InvalidOperationException("OpenCodeSurface was not found.");
        _targetSelector = this.FindControl<ComboBox>("TargetSelector") ?? throw new InvalidOperationException("TargetSelector was not found.");
        _workspacePathBox = this.FindControl<TextBox>("WorkspacePathBox") ?? throw new InvalidOperationException("WorkspacePathBox was not found.");
        _managedWslPicker = this.FindControl<ManagedWslWorkspacePicker>("ManagedWslWorkspacePicker") ?? throw new InvalidOperationException("ManagedWslWorkspacePicker was not found.");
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
        _runRemountProbeButton = this.FindControl<Button>("RunRemountProbeButton") ?? throw new InvalidOperationException("RunRemountProbeButton was not found.");
        _copyDiagnosticsButton = this.FindControl<Button>("CopyDiagnosticsButton") ?? throw new InvalidOperationException("CopyDiagnosticsButton was not found.");
        _copyTaskTruthJsonButton = this.FindControl<Button>("CopyTaskTruthJsonButton") ?? throw new InvalidOperationException("CopyTaskTruthJsonButton was not found.");
        _debugLogList = this.FindControl<ListBox>("DebugLogList") ?? throw new InvalidOperationException("DebugLogList was not found.");

        HostBridge = new DebugHostBridge(
            () => this,
            AppendDebugEntry,
            AppendDebugEntry,
            suppressDefaultShellOpen: request => ShouldSuppressDefaultShellOpenForManagedWsl(ControlSurface.RuntimeConfiguration, request),
            defaultOpenWorkspacePathProvider: ResolveDefaultOpenWorkspacePath);
        ControlSurface.HostBridge = HostBridge;
        ControlSurface.PlaceholderText = "Type a smoke-test prompt for the active workspace";

        _targetSelector.SelectedIndex = 0;
        _workspacePathBox.Text = settings.WorkspacePath;
        _managedWslPicker.Service = _managedWslWorkspaceService;
        _managedWslPicker.Distro = DefaultManagedWslDistro;
        _managedWslPicker.LinuxWorkspacePath = "/home/user/repo";
        _storageRootBox.Text = settings.StorageRoot;
        ContextByteCount = DefaultContextBytes;
        _autosaveCheckBox.IsChecked = settings.AutosaveEnabled;
        _hostDialogRoutingCheckBox.IsChecked = false;
        _debugLogList.ItemsSource = _debugEntries;
        _resetButton.IsEnabled = false;
        _backButton.IsEnabled = false;
        _copyTaskTruthJsonButton.IsEnabled = _diagnosticsSettings.HttpEnabled;

        WireManagedWslPickerEvents();
        WireControlEvents();
        Opened += OnOpened;
        Closing += OnClosing;
        AppendDebugEntry(_autoStartEnabled ? "debug host initialized; auto-start pending" : "debug host initialized; auto-start disabled");
        AppendDebugEntry(_diagnosticsSettings.HttpEnabled ? "diagnostics HTTP start pending" : "diagnostics HTTP disabled");
    }

    public OpenCodeControl ControlSurface { get; }

    public DebugHostBridge HostBridge { get; }

    internal static bool ShouldSuppressDefaultShellOpenForManagedWsl(
        OpenCodeRuntimeConfiguration? configuration,
        OpenCodeExternalOpenRequest request)
    {
        return configuration?.AcquisitionKind == OpenCodeRuntimeAcquisitionKind.ManagedWsl
            && request.Kind == OpenCodeExternalOpenKind.File;
    }

    private string? ResolveDefaultOpenWorkspacePath()
    {
        if (!string.IsNullOrWhiteSpace(ControlSurface.RuntimeConfiguration?.WorkspacePath))
        {
            return ControlSurface.RuntimeConfiguration.WorkspacePath;
        }

        return string.IsNullOrWhiteSpace(WorkspacePath) ? null : WorkspacePath;
    }

    public IReadOnlyList<string> DebugLogEntries => _debugEntries;

    public string WorkspacePath
    {
        get => _workspacePathBox.Text ?? string.Empty;
        set => _workspacePathBox.Text = value;
    }

    public bool ManagedUbuntuWslEnabled
    {
        get => _targetSelector.SelectedIndex == 1;
        set => _targetSelector.SelectedIndex = value ? 1 : 0;
    }

    public string WslDistro
    {
        get => _managedWslPicker.Distro;
        set => _managedWslPicker.Distro = value;
    }

    internal IReadOnlyList<string> WslDistroOptions => _managedWslPicker.DistroOptions;

    public string LinuxWorkspacePath
    {
        get => _managedWslPicker.LinuxWorkspacePath;
        set => _managedWslPicker.LinuxWorkspacePath = value;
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

        var managedWsl = ManagedUbuntuWslEnabled;
        string workspacePath;
        OpenCodeRuntimeExecutionTarget? executionTarget = null;
        var acquisitionKind = OpenCodeRuntimeAcquisitionKind.BuiltInCurrentRid;
        if (managedWsl)
        {
            var rawDistro = WslDistro;
            if (string.IsNullOrWhiteSpace(rawDistro))
            {
                errorMessage = "Ubuntu WSL distro is required for managed Ubuntu WSL.";
                return false;
            }

            if (!OpenCodeManagedWslWorkspaceInput.IsSupportedManagedUbuntuDistroName(rawDistro))
            {
                errorMessage = "Managed Ubuntu WSL first-slice support accepts only Ubuntu or Ubuntu-* distro names.";
                return false;
            }

            var distro = rawDistro.Trim();

            if (!OpenCodeManagedWslWorkspaceInput.TryNormalizeLinuxWorkspacePath(LinuxWorkspacePath, out workspacePath))
            {
                errorMessage = "Linux workspace path must be an absolute Linux path such as /home/user/repo and cannot contain control characters.";
                return false;
            }

            acquisitionKind = OpenCodeRuntimeAcquisitionKind.ManagedWsl;
            executionTarget = new OpenCodeRuntimeExecutionTarget(OpenCodeRuntimeTargetKind.WslDistro, distro, workspacePath);
        }
        else
        {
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
        }

        var runtimeConfiguration = new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspacePath,
            ExistingSessionId = string.IsNullOrWhiteSpace(existingSessionId) ? null : existingSessionId.Trim(),
            AcquisitionKind = acquisitionKind,
            ExecutionTarget = executionTarget,
            PreferredModel = _startupModel,
        };

        string? storageRoot = null;
        var persistenceOptions = OpenCodePersistenceOptions.Disabled;
        if (acquisitionKind == OpenCodeRuntimeAcquisitionKind.ManagedWsl)
        {
            try
            {
                storageRoot = EnsureManagedWslDebugEnvironmentStorageRoot(StorageRoot);
            }
            catch (Exception ex)
            {
                errorMessage = $"Managed WSL storage root is invalid: {ex.Message}";
                return false;
            }
        }
        else if (AutosaveEnabled)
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
        }

        if (AutosaveEnabled)
        {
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
        if (pendingConfiguration.RuntimeConfiguration.AcquisitionKind == OpenCodeRuntimeAcquisitionKind.ManagedWsl)
        {
            ManagedUbuntuWslEnabled = true;
            WslDistro = pendingConfiguration.RuntimeConfiguration.ExecutionTarget?.Authority ?? DefaultManagedWslDistro;
            LinuxWorkspacePath = pendingConfiguration.RuntimeConfiguration.ExecutionTarget?.WorkspacePath ?? pendingConfiguration.RuntimeConfiguration.WorkspacePath;
        }
        else
        {
            WorkspacePath = pendingConfiguration.RuntimeConfiguration.WorkspacePath;
        }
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
        _managedWslPicker.ClosePicker();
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
        _runRemountProbeButton.IsEnabled = false;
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
            Environment.SetEnvironmentVariable(StreamDiagnosticsEnvironmentVariable, _previousStreamDiagnosticsEnvironment);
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
            SetSampleStatus(errorMessage ?? "Debug host configuration is invalid.");
            AppendDebugEntry(errorMessage ?? "debug host configuration rejected");
            return;
        }

        SetConfigurationEnabled(false);
        _startButton.IsEnabled = false;
        _resetButton.IsEnabled = false;
        _runRemountProbeButton.IsEnabled = false;
        SetSampleStatus("Restarting control with pending debug-host configuration...");
        AppendDebugEntry(DebugHostDebugLogEntry.CreatePathEntry(
            $"restart requested for workspace '{pendingConfiguration!.RuntimeConfiguration.WorkspacePath}' with model '{pendingConfiguration.RuntimeConfiguration.PreferredModel}'",
            pendingConfiguration.RuntimeConfiguration.WorkspacePath));

        try
        {
            await ResetControlAndTrackStateAsync();
            _activeSessionId = null;
            _navigationBackStack.Clear();
            ApplyPendingConfiguration(pendingConfiguration);
            await StartControlAndTrackStateAsync();
            _activeSessionId = ControlSurface.ActiveSessionId;
            UpdateNavigationStatus();
            SetSampleStatus("Control restarted. The first prompt, slash command, or shell command creates the OpenCode session if needed.");
            AppendDebugEntry(_activeSessionId is null ? "control restart completed without an active session" : $"control restart attached active session: {_activeSessionId}");
            SetConfigurationEnabled(true);
            _startButton.IsEnabled = true;
            _resetButton.IsEnabled = true;
            _runRemountProbeButton.IsEnabled = true;
        }
        catch (Exception ex)
        {
            SetConfigurationEnabled(true);
            _startButton.IsEnabled = true;
            _resetButton.IsEnabled = true;
            _runRemountProbeButton.IsEnabled = true;
            SetSampleStatus($"Start failed: {ex.Message}");
            AppendDebugEntry($"start failed: {ex.Message}");
        }
    }

    private async void OnResetClick(object? sender, RoutedEventArgs e)
    {
        SetConfigurationEnabled(false);
        _startButton.IsEnabled = false;
        _resetButton.IsEnabled = false;
        _runRemountProbeButton.IsEnabled = false;
        SetSampleStatus("Resetting control...");
        AppendDebugEntry("reset requested by debug host");

        try
        {
            await ResetControlAndTrackStateAsync();
            _activeSessionId = null;
            _navigationBackStack.Clear();
            UpdateNavigationStatus();
            SetConfigurationEnabled(true);
            _startButton.IsEnabled = true;
            _runRemountProbeButton.IsEnabled = true;
            ControlSurface.HeaderTitle = null;
            ControlSurface.PlaceholderText = "Type a smoke-test prompt for the active workspace";
            SetSampleStatus("Reset complete. Adjust debug-host settings and use Start / Restart to start again.");
            AppendDebugEntry("control reset completed");
        }
        catch (Exception ex)
        {
            SetConfigurationEnabled(true);
            _startButton.IsEnabled = true;
            _resetButton.IsEnabled = true;
            _runRemountProbeButton.IsEnabled = true;
            SetSampleStatus($"Reset failed: {ex.Message}");
            AppendDebugEntry($"reset failed: {ex.Message}");
        }
    }

    private void OnClearLogClick(object? sender, RoutedEventArgs e)
    {
        _debugEntries.Clear();
        _structuredDebugEntries.Clear();
        AppendDebugEntry("debug log cleared");
    }

    private async void OnCopyDiagnosticsClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            var request = new DebugHostDiagnosticsRequest(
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

    private async void OnCopyTaskTruthJsonClick(object? sender, RoutedEventArgs e)
    {
        if (!_diagnosticsSettings.HttpEnabled)
        {
            SetSampleStatus("Task-truth diagnostics are disabled. Start DebugHost with diagnostics HTTP enabled to copy Task Truth JSON.");
            AppendDebugEntry("task-truth diagnostics copy blocked: diagnostics HTTP disabled");
            return;
        }

        try
        {
            var snapshot = await CaptureTaskTruthDiagnosticsAsync("copy", 300, CancellationToken.None);
            var json = JsonSerializer.Serialize(snapshot, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true });
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard is null)
            {
                SetSampleStatus("Clipboard is unavailable; no-text task-truth JSON was not copied.");
                AppendDebugEntry("task-truth diagnostics copy failed: clipboard unavailable");
                return;
            }

            await clipboard.SetTextAsync(json);
            SetSampleStatus("No-text task-truth diagnostic JSON copied. Prompts, outputs, paths, raw IDs, provider/model/agent/account values, secrets, tool inputs, and raw payloads are excluded.");
            AppendDebugEntry("no-text task-truth diagnostic JSON copied to clipboard");
        }
        catch (Exception)
        {
            SetSampleStatus("Task-truth diagnostic copy failed. Exception text was not copied or logged by the task-truth surface.");
            AppendDebugEntry("task-truth diagnostics copy failed: capture-failed");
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
        _runRemountProbeButton.IsEnabled = false;
        SetSampleStatus($"Appending {FormatByteCount(byteCount)} of visible generated context to conversation history...");
        AppendDebugEntry($"visible context append requested: bytes={byteCount.ToString(CultureInfo.InvariantCulture)}");

        try
        {
            var payload = BuildContextPayload(byteCount);
            var visibleContext = new OpenCodeVisibleContext(payload)
            {
                Label = $"Debug host generated context ({FormatByteCount(byteCount)})",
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
            _runRemountProbeButton.IsEnabled = true;
        }
    }

    private async Task AppendVisibleContextWithStartupFallbackAsync(OpenCodeVisibleContext visibleContext)
    {
        if (_controlStartupState is not (DebugControlStartupState.Unstarted or DebugControlStartupState.Reset))
        {
            await ControlSurface.AppendVisibleContextAsync(visibleContext);
            return;
        }

        if (!TryCreatePendingConfiguration(out var pendingConfiguration, out var errorMessage))
        {
            throw new InvalidOperationException(errorMessage ?? "Debug host configuration is invalid.");
        }

        ApplyPendingConfiguration(pendingConfiguration!);
        await StartControlAndTrackStateAsync();
        await ControlSurface.AppendVisibleContextAsync(visibleContext);
    }

    private async void OnRunRemountProbeClick(object? sender, RoutedEventArgs e)
    {
        if (_remountProbeRunning || _shutdownStarted || _controlStartupState == DebugControlStartupState.Starting)
        {
            return;
        }

        _remountProbeRunning = true;
        SetConfigurationEnabled(false);
        _startButton.IsEnabled = false;
        _resetButton.IsEnabled = false;
        _appendVisibleContextButton.IsEnabled = false;
        _runRemountProbeButton.IsEnabled = false;
        SetSampleStatus("Running OpenCodeControl remount performance probe...");
        AppendDebugEntry("remount probe requested");

        try
        {
            var result = await RunRemountProbeAsync();
            var sessionText = string.IsNullOrWhiteSpace(result.ActiveSessionId) ? "none" : result.ActiveSessionId;
            var message = $"Remount probe completed in {result.Elapsed.TotalMilliseconds.ToString("N1", CultureInfo.InvariantCulture)} ms; transcriptRows={result.TranscriptRowCount.ToString(CultureInfo.InvariantCulture)}; activeSession={sessionText}; sameControl={result.SameControl}; sameSession={result.SameSession}.";
            SetSampleStatus(message);
            AppendDebugEntry(message.Replace("Remount", "remount", StringComparison.Ordinal));
        }
        catch (Exception ex)
        {
            SetSampleStatus($"Remount probe failed: {ex.Message}");
            AppendDebugEntry($"remount probe failed: {ex.Message}");
        }
        finally
        {
            _remountProbeRunning = false;
            SetConfigurationEnabled(true);
            _startButton.IsEnabled = true;
            _resetButton.IsEnabled = _controlStartupState is DebugControlStartupState.Started;
            _appendVisibleContextButton.IsEnabled = true;
            _runRemountProbeButton.IsEnabled = !_shutdownStarted;
        }
    }

    private async Task<DebugHostRemountProbeResult> RunRemountProbeAsync()
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            return await Dispatcher.UIThread.InvokeAsync(RunRemountProbeAsync, DispatcherPriority.Normal);
        }

        var sessionBefore = ControlSurface.Session;
        var controlBefore = ControlSurface;
        var activeSessionBefore = ControlSurface.ActiveSessionId;
        var transcriptRows = sessionBefore?.Messages.Count ?? 0;
        var restoreControlFocus = IsFocusedWithin(ControlSurface);
        var parent = ControlSurface.Parent;
        var stopwatch = Stopwatch.StartNew();
        switch (parent)
        {
            case Panel parentPanel:
                var index = parentPanel.Children.IndexOf(ControlSurface);
                if (index < 0)
                {
                    throw new InvalidOperationException("OpenCodeControl is not a child of its panel parent.");
                }

                var panelReattached = false;
                try
                {
                    parentPanel.Children.RemoveAt(index);
                    await WaitForRemountProbeSchedulingAsync();
                    ReattachToPanel(parentPanel, index);
                    panelReattached = true;
                }
                finally
                {
                    if (!panelReattached && ControlSurface.Parent is null)
                    {
                        ReattachToPanel(parentPanel, index);
                    }
                }

                break;
            case Decorator parentDecorator when ReferenceEquals(parentDecorator.Child, ControlSurface):
                var decoratorReattached = false;
                try
                {
                    parentDecorator.Child = null;
                    await WaitForRemountProbeSchedulingAsync();
                    parentDecorator.Child = ControlSurface;
                    decoratorReattached = true;
                }
                finally
                {
                    if (!decoratorReattached && ControlSurface.Parent is null && parentDecorator.Child is null)
                    {
                        parentDecorator.Child = ControlSurface;
                    }
                }

                break;
            case ContentControl parentContentControl when ReferenceEquals(parentContentControl.Content, ControlSurface):
                var contentControlReattached = false;
                try
                {
                    parentContentControl.Content = null;
                    await WaitForRemountProbeSchedulingAsync();
                    parentContentControl.Content = ControlSurface;
                    contentControlReattached = true;
                }
                finally
                {
                    if (!contentControlReattached && ControlSurface.Parent is null && parentContentControl.Content is null)
                    {
                        parentContentControl.Content = ControlSurface;
                    }
                }

                break;
            default:
                throw new InvalidOperationException("OpenCodeControl remount probe requires a Panel, Decorator, or ContentControl parent.");
        }

        await WaitForRemountProbeSchedulingAsync();
        stopwatch.Stop();

        if (restoreControlFocus)
        {
            ControlSurface.FocusComposer();
        }

        return new DebugHostRemountProbeResult(
            stopwatch.Elapsed,
            transcriptRows,
            ControlSurface.ActiveSessionId,
            ReferenceEquals(controlBefore, ControlSurface),
            ReferenceEquals(sessionBefore, ControlSurface.Session)
                && string.Equals(activeSessionBefore, ControlSurface.ActiveSessionId, StringComparison.Ordinal));
    }

    private void ReattachToPanel(Panel parentPanel, int index)
    {
        if (index <= parentPanel.Children.Count)
        {
            parentPanel.Children.Insert(index, ControlSurface);
        }
        else
        {
            parentPanel.Children.Add(ControlSurface);
        }
    }

    protected virtual async Task WaitForRemountProbeSchedulingAsync()
    {
        await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Render);
        await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background);
    }

    private async void OnBackClick(object? sender, RoutedEventArgs e)
    {
        if (_navigationBackStack.Count == 0)
        {
            return;
        }

        await NavigateToExistingSessionAsync(_navigationBackStack.Pop(), pushCurrent: false);
    }

    private async void OnRefreshWslDistrosClick(object? sender, RoutedEventArgs e)
    {
        await RefreshManagedWslDistrosAsync();
    }

    private async void OnBrowseWslWorkspaceClick(object? sender, RoutedEventArgs e)
    {
        await BrowseManagedWslWorkspaceAsync();
    }

    private async void OnCheckWslPathClick(object? sender, RoutedEventArgs e)
    {
        await CheckManagedWslPathAsync();
    }

    internal Task RefreshManagedWslDistrosAsync()
    {
        return _managedWslPicker.RefreshDistrosAsync();
    }

    internal Task BrowseManagedWslWorkspaceAsync()
    {
        return _managedWslPicker.BrowseWorkspaceAsync();
    }

    internal Task CheckManagedWslPathAsync()
    {
        return _managedWslPicker.CheckPathAsync();
    }

    private void WireManagedWslPickerEvents()
    {
        _targetSelector.SelectionChanged += (_, _) => _managedWslPicker.InvalidatePendingOperations();
        _managedWslPicker.StatusChanged += (_, message) => SetSampleStatus(message);
        _managedWslPicker.DistroRefreshCompleted += (_, result) =>
            AppendDebugEntry($"managed WSL distro refresh completed: count={result.DistroNames.Count.ToString(CultureInfo.InvariantCulture)}");
        _managedWslPicker.WorkspaceSelected += (_, _) => ManagedUbuntuWslEnabled = true;
        _managedWslPicker.DiagnosticRequested += (_, args) =>
        {
            if (string.IsNullOrWhiteSpace(args.Path))
            {
                AppendDebugEntry(args.Message);
                return;
            }

            AppendDebugEntry(DebugHostDebugLogEntry.CreatePathEntry(args.Message, args.Path));
        };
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
            AppendDebugEntry(DebugHostDebugLogEntry.CreateExternalOpenEntry(
                "external open requested",
                args.Request,
                $"; hostBridge={args.HandledByHostBridge}"));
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
            await ResetControlForNavigationAndTrackStateAsync();
            if (!TryConfigureControlForStart(out var errorMessage, sessionId))
            {
                throw new InvalidOperationException(errorMessage ?? "Debug host configuration is invalid.");
            }

            await StartControlForNavigationAndTrackStateAsync();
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
        _configurationEnabled = enabled;
        _targetSelector.IsEnabled = enabled;
        _workspacePathBox.IsEnabled = enabled;
        _managedWslPicker.ConfigurationEnabled = enabled;
        _storageRootBox.IsEnabled = enabled;
        _contextBytesBox.IsEnabled = enabled;
        _autosaveCheckBox.IsEnabled = enabled;
        _hostDialogRoutingCheckBox.IsEnabled = enabled;
        _appendVisibleContextButton.IsEnabled = enabled;
        _runRemountProbeButton.IsEnabled = enabled && !_shutdownStarted && !_remountProbeRunning && _controlStartupState != DebugControlStartupState.Starting;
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
            _diagnosticsServer = new DebugHostDiagnosticsServer(_diagnosticsSettings, CaptureDiagnosticsAsync, AppendDebugEntry, CaptureDiagnosticWindowsAsync, CaptureTaskTruthDiagnosticsAsync);
            await _diagnosticsServer.StartAsync();
        }
        catch (Exception ex)
        {
            AppendDebugEntry($"diagnostics HTTP start failed: {ex.Message}");
        }
    }

    internal async Task<DebugHostDiagnosticSnapshot> CaptureDiagnosticsAsync(
        DebugHostDiagnosticsRequest request,
        CancellationToken cancellationToken)
    {
        var control = await ControlSurface.ExportDiagnosticSnapshotAsync(request.ToControlOptions(), cancellationToken);
        var hostState = await Dispatcher.UIThread.InvokeAsync(() => CaptureHostState(request));
        var endpoint = _diagnosticsServer?.Endpoint;
        var redaction = new DebugHostDiagnosticsRedaction(
            request.IncludeText,
            request.MaxTextChars,
            request.IncludeToolInputs,
            request.IncludePaths,
            request.IncludeRawPayload);
        return new DebugHostDiagnosticSnapshot(
            new DebugHostDiagnosticsHealth(
                "OpenCodeAvalonia.DebugHost.Diagnostics",
                typeof(MainWindow).Assembly.GetName().Version?.ToString() ?? "0.0.0",
                _startedAtUtc,
                _activeSessionId,
                Environment.ProcessId,
                ReadOnly: true),
            new DebugHostDiagnosticsConfig(
                _diagnosticsSettings.HttpEnabled,
                "127.0.0.1",
                endpoint?.Port ?? _diagnosticsSettings.Port,
                string.IsNullOrWhiteSpace(_diagnosticsSettings.Token) ? "generated-per-process" : "provided",
                [
                    "/debug/health",
                    "/debug/config",
                    "/debug/host",
                    "/debug/session",
                    "/debug/messages",
                    "/debug/work-boundaries",
                    "/debug/projection",
                    "/debug/events",
                    "/debug/diagnostic-snapshot",
                    "/debug/diagnostic-windows",
                    "/debug/diagnostic-windows/export",
                    "/debug/diagnostic-windows/latest",
                    "/debug/diagnostic-windows/current",
                    "/debug/task-truth/latest",
                    "/debug/task-truth/export",
                ],
                redaction),
            hostState,
            control,
            redaction);
    }

    internal async Task<DebugHostDiagnosticWindowsSnapshot> CaptureDiagnosticWindowsAsync(CancellationToken cancellationToken)
    {
        var windows = await ControlSurface.ExportDiagnosticTraceWindowsAsync(cancellationToken);
        var redaction = new DebugHostDiagnosticsRedaction(
            IncludeText: false,
            MaxTextChars: 0,
            IncludeToolInputs: false,
            IncludePaths: false,
            IncludeRawPayload: false);
        return new DebugHostDiagnosticWindowsSnapshot(
            "debug-host-diagnostic-windows.v1",
            windows.CapturedAtUtc,
            windows.RetentionLimit,
            windows.EventLimitPerWindow,
            windows.DroppedWindowCount,
            windows.Current is null ? null : DebugHostDiagnosticWindow.From(windows.Current, redaction),
            windows.Completed.Select(window => DebugHostDiagnosticWindow.From(window, redaction)).ToArray(),
            redaction);
    }

    internal Task<OpenCodeTaskTruthDiagnosticSnapshot> CaptureTaskTruthDiagnosticsAsync(string trigger, int historyLimit, CancellationToken cancellationToken)
    {
        var context = new OpenCodeTaskTruthDiagnosticCaptureContext(
            string.IsNullOrWhiteSpace(trigger) ? "latest" : trigger.Trim(),
            "debug-host.task-truth",
            Math.Clamp(historyLimit, 0, 1000),
            _taskTruthTokens);
        return ControlSurface.ExportTaskTruthDiagnosticsAsync(context, cancellationToken);
    }

    private DebugHostDiagnosticsState CaptureHostState(DebugHostDiagnosticsRequest request)
    {
        return new DebugHostDiagnosticsState(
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
                _structuredDebugEntries,
                _diagnosticsServer?.Token ?? _diagnosticsSettings.Token,
                request.DebugLogLimit,
                request.IncludePaths,
                WorkspacePath,
                LinuxWorkspacePath,
                StorageRoot));
    }

    internal static IReadOnlyList<string> RedactDiagnosticLogEntries(
        IEnumerable<string> entries,
        string? diagnosticsToken,
        int limit,
        bool includePaths = true,
        params string?[] knownPaths)
    {
        return RedactDiagnosticLogEntries(
            entries.Select(DebugHostDebugLogEntry.Create),
            diagnosticsToken,
            limit,
            includePaths,
            knownPaths);
    }

    internal static IReadOnlyList<string> RedactDiagnosticLogEntries(
        IEnumerable<DebugHostDebugLogEntry> entries,
        string? diagnosticsToken,
        int limit,
        bool includePaths = true,
        params string?[] knownPaths)
    {
        var boundedLimit = Math.Clamp(limit, 0, 300);
        return entries
            .Take(boundedLimit)
            .Select(entry => entry.ToDiagnosticString(diagnosticsToken, includePaths, knownPaths))
            .ToArray();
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
        AppendDebugEntry(DebugHostDebugLogEntry.Create(message));
    }

    private void AppendDebugEntry(DebugHostDebugLogEntry entry)
    {
        var timestampedEntry = entry.WithTimestamp(DateTimeOffset.Now);
        if (Dispatcher.UIThread.CheckAccess())
        {
            AddDebugEntry(timestampedEntry);
            return;
        }

        Dispatcher.UIThread.Post(() => AddDebugEntry(timestampedEntry));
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

    private async Task ResetControlAndTrackStateAsync()
    {
        await ResetControlAsync();
        _controlStartupState = DebugControlStartupState.Reset;
    }

    private async Task ResetControlForNavigationAndTrackStateAsync()
    {
        await ResetControlForNavigationAsync();
        _controlStartupState = DebugControlStartupState.Reset;
    }

    private async Task StartControlAndTrackStateAsync()
    {
        var previous = _controlStartupState;
        _controlStartupState = DebugControlStartupState.Starting;
        try
        {
            await StartControlAsync();
            _controlStartupState = DebugControlStartupState.Started;
        }
        catch
        {
            _controlStartupState = previous;
            throw;
        }
    }

    private async Task StartControlForNavigationAndTrackStateAsync()
    {
        var previous = _controlStartupState;
        _controlStartupState = DebugControlStartupState.Starting;
        try
        {
            await StartControlForNavigationAsync();
            _controlStartupState = DebugControlStartupState.Started;
        }
        catch
        {
            _controlStartupState = previous;
            throw;
        }
    }

    protected virtual Task ShutdownControlAsync()
    {
        return ControlSurface.ShutdownAsync();
    }

    private async Task StartFromPendingConfigurationAsync(string statusMessage, string logPrefix, string? existingSessionId = null)
    {
        if (!TryCreatePendingConfiguration(out var pendingConfiguration, out var errorMessage, existingSessionId))
        {
            SetSampleStatus(errorMessage ?? "Debug host configuration is invalid.");
            AppendDebugEntry(errorMessage ?? $"{logPrefix} configuration rejected");
            return;
        }

        SetConfigurationEnabled(false);
        _startButton.IsEnabled = false;
        _resetButton.IsEnabled = false;
        _runRemountProbeButton.IsEnabled = false;
        SetSampleStatus(statusMessage);
        AppendDebugEntry(DebugHostDebugLogEntry.CreatePathEntry(
            $"{logPrefix} initializing control for workspace '{pendingConfiguration!.RuntimeConfiguration.WorkspacePath}' with model '{pendingConfiguration.RuntimeConfiguration.PreferredModel}'",
            pendingConfiguration.RuntimeConfiguration.WorkspacePath));

        try
        {
            ApplyPendingConfiguration(pendingConfiguration);
            await StartControlAndTrackStateAsync();
            _activeSessionId = ControlSurface.ActiveSessionId;
            UpdateNavigationStatus();
            SetSampleStatus("Control initialized. The first prompt, slash command, or shell command creates the OpenCode session.");
            AppendDebugEntry(_activeSessionId is null ? $"{logPrefix} completed without an active session" : $"{logPrefix} attached active session: {_activeSessionId}");
            SetConfigurationEnabled(true);
            _startButton.IsEnabled = true;
            _resetButton.IsEnabled = true;
            _runRemountProbeButton.IsEnabled = true;
        }
        catch (Exception ex)
        {
            SetConfigurationEnabled(true);
            _startButton.IsEnabled = true;
            _resetButton.IsEnabled = true;
            _runRemountProbeButton.IsEnabled = true;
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

    private static bool IsFocusedWithin(Control control)
    {
        return control.IsFocused
            || control.GetVisualDescendants().OfType<Control>().Any(static descendant => descendant.IsFocused);
    }

    private static string BuildContextPayload(long byteCount)
    {
        var targetLength = checked((int)byteCount);
        var builder = new StringBuilder(targetLength);
        AppendUntilTarget(builder, targetLength, $"[debug-host generated ASCII context payload: {byteCount.ToString("N0", CultureInfo.InvariantCulture)} bytes; visible conversation history context for the next manual prompt]\n");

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

    private void AddDebugEntry(DebugHostDebugLogEntry entry)
    {
        _debugEntries.Insert(0, entry.Message);
        _structuredDebugEntries.Insert(0, entry);
        while (_debugEntries.Count > MaxDebugEntries)
        {
            _debugEntries.RemoveAt(_debugEntries.Count - 1);
            _structuredDebugEntries.RemoveAt(_structuredDebugEntries.Count - 1);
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

    private static string EnsureManagedWslDebugEnvironmentStorageRoot(string configuredStorageRoot)
    {
        var candidateStorageRoot = NormalizePath(configuredStorageRoot);
        var candidateEnvironmentRoot = Directory.GetParent(candidateStorageRoot)?.FullName;
        if (!string.IsNullOrWhiteSpace(candidateEnvironmentRoot)
            && File.Exists(Path.Combine(candidateEnvironmentRoot, "environment-metadata.json")))
        {
            Directory.CreateDirectory(candidateStorageRoot);
            return candidateStorageRoot;
        }

        var environmentRoot = Path.Combine(candidateStorageRoot, "source-dev");
        Directory.CreateDirectory(environmentRoot);
        var metadata = new
        {
            schemaVersion = 1,
            profile = "SourceDev",
            environmentRootKind = "source-dev",
            installId = "source-dev",
            appVersion = typeof(MainWindow).Assembly.GetName().Version?.ToString() ?? "unknown",
            validationCaveats = "DebugHost source/dev profile; not a packaged release artifact",
            lastObservedUtc = DateTimeOffset.UtcNow,
        };
        File.WriteAllText(
            Path.Combine(environmentRoot, "environment-metadata.json"),
            JsonSerializer.Serialize(metadata, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true }));
        var storageRoot = Path.Combine(environmentRoot, "runtime-storage");
        Directory.CreateDirectory(storageRoot);
        return storageRoot;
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

    internal sealed record DebugHostRemountProbeResult(
        TimeSpan Elapsed,
        int TranscriptRowCount,
        string? ActiveSessionId,
        bool SameControl,
        bool SameSession);

    private enum DebugControlStartupState
    {
        Unstarted,
        Starting,
        Started,
        Reset,
    }
}
