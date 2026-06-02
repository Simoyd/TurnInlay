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
    private readonly ObservableCollection<string> _wslDistroNames = new();
    private readonly IDebugHostManagedWslWorkspaceService _managedWslWorkspaceService;
    private readonly bool _autoStartEnabled;
    private readonly OpenCodeModelSelection? _startupModel;
    private readonly DebugHostDiagnosticsSettings _diagnosticsSettings;
    private readonly string? _previousStreamDiagnosticsEnvironment;
    private readonly DateTimeOffset _startedAtUtc = DateTimeOffset.UtcNow;
    private readonly TextBox _workspacePathBox;
    private readonly ComboBox _targetSelector;
    private readonly TextBox _wslDistroBox;
    private readonly ComboBox _wslDistroSelector;
    private readonly TextBox _linuxWorkspacePathBox;
    private readonly TextBox _storageRootBox;
    private readonly TextBox _contextBytesBox;
    private readonly CheckBox _autosaveCheckBox;
    private readonly CheckBox _hostDialogRoutingCheckBox;
    private readonly TextBlock _sampleStatusText;
    private readonly TextBlock _navigationStatusText;
    private readonly Button _startButton;
    private readonly Button _resetButton;
    private readonly Button _backButton;
    private readonly Button _refreshWslDistrosButton;
    private readonly Button _browseWslWorkspaceButton;
    private readonly Button _checkWslPathButton;
    private readonly Button _appendVisibleContextButton;
    private readonly Button _copyDiagnosticsButton;
    private readonly ListBox _debugLogList;
    private readonly Stack<string> _navigationBackStack = new();
    private DebugHostDiagnosticsServer? _diagnosticsServer;
    private string? _activeSessionId;
    private DebugControlStartupState _controlStartupState = DebugControlStartupState.Unstarted;
    private bool _shutdownStarted;
    private bool _closeAfterShutdown;
    private bool _wslUiClosed;
    private bool _configurationEnabled = true;
    private int _wslInputRevision;
    private CancellationTokenSource? _wslOperationCancellation;

    public MainWindow()
        : this(DebugHostSettings.CreateDefault())
    {
    }

    public MainWindow(DebugHostSettings settings)
        : this(settings, new DebugHostManagedWslWorkspaceService())
    {
    }

    internal MainWindow(DebugHostSettings settings, IDebugHostManagedWslWorkspaceService managedWslWorkspaceService)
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
        _wslDistroBox = this.FindControl<TextBox>("WslDistroBox") ?? throw new InvalidOperationException("WslDistroBox was not found.");
        _wslDistroSelector = this.FindControl<ComboBox>("WslDistroSelector") ?? throw new InvalidOperationException("WslDistroSelector was not found.");
        _linuxWorkspacePathBox = this.FindControl<TextBox>("LinuxWorkspacePathBox") ?? throw new InvalidOperationException("LinuxWorkspacePathBox was not found.");
        _storageRootBox = this.FindControl<TextBox>("StorageRootBox") ?? throw new InvalidOperationException("StorageRootBox was not found.");
        _contextBytesBox = this.FindControl<TextBox>("ContextBytesBox") ?? throw new InvalidOperationException("ContextBytesBox was not found.");
        _autosaveCheckBox = this.FindControl<CheckBox>("AutosaveCheckBox") ?? throw new InvalidOperationException("AutosaveCheckBox was not found.");
        _hostDialogRoutingCheckBox = this.FindControl<CheckBox>("HostDialogRoutingCheckBox") ?? throw new InvalidOperationException("HostDialogRoutingCheckBox was not found.");
        _sampleStatusText = this.FindControl<TextBlock>("SampleStatusText") ?? throw new InvalidOperationException("SampleStatusText was not found.");
        _navigationStatusText = this.FindControl<TextBlock>("NavigationStatusText") ?? throw new InvalidOperationException("NavigationStatusText was not found.");
        _startButton = this.FindControl<Button>("StartButton") ?? throw new InvalidOperationException("StartButton was not found.");
        _resetButton = this.FindControl<Button>("ResetButton") ?? throw new InvalidOperationException("ResetButton was not found.");
        _backButton = this.FindControl<Button>("BackButton") ?? throw new InvalidOperationException("BackButton was not found.");
        _refreshWslDistrosButton = this.FindControl<Button>("RefreshWslDistrosButton") ?? throw new InvalidOperationException("RefreshWslDistrosButton was not found.");
        _browseWslWorkspaceButton = this.FindControl<Button>("BrowseWslWorkspaceButton") ?? throw new InvalidOperationException("BrowseWslWorkspaceButton was not found.");
        _checkWslPathButton = this.FindControl<Button>("CheckWslPathButton") ?? throw new InvalidOperationException("CheckWslPathButton was not found.");
        _appendVisibleContextButton = this.FindControl<Button>("AppendVisibleContextButton") ?? throw new InvalidOperationException("AppendVisibleContextButton was not found.");
        _copyDiagnosticsButton = this.FindControl<Button>("CopyDiagnosticsButton") ?? throw new InvalidOperationException("CopyDiagnosticsButton was not found.");
        _debugLogList = this.FindControl<ListBox>("DebugLogList") ?? throw new InvalidOperationException("DebugLogList was not found.");

        HostBridge = new DebugHostBridge(
            () => this,
            AppendDebugEntry,
            AppendDebugEntry,
            suppressDefaultShellOpen: request => ShouldSuppressDefaultShellOpenForManagedWsl(ControlSurface.RuntimeConfiguration, request));
        ControlSurface.HostBridge = HostBridge;
        ControlSurface.PlaceholderText = "Type a smoke-test prompt for the active workspace";

        _targetSelector.SelectedIndex = 0;
        _workspacePathBox.Text = settings.WorkspacePath;
        _wslDistroBox.Text = DefaultManagedWslDistro;
        _linuxWorkspacePathBox.Text = "/home/user/repo";
        _storageRootBox.Text = settings.StorageRoot;
        ContextByteCount = DefaultContextBytes;
        _autosaveCheckBox.IsChecked = settings.AutosaveEnabled;
        _hostDialogRoutingCheckBox.IsChecked = false;
        _debugLogList.ItemsSource = _debugEntries;
        _wslDistroSelector.ItemsSource = _wslDistroNames;
        _resetButton.IsEnabled = false;
        _backButton.IsEnabled = false;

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
        get => _wslDistroBox.Text ?? string.Empty;
        set
        {
            _wslDistroBox.Text = value;
            SelectWslDistroOption(value);
        }
    }

    internal IReadOnlyList<string> WslDistroOptions => _wslDistroNames;

    public string LinuxWorkspacePath
    {
        get => _linuxWorkspacePathBox.Text ?? string.Empty;
        set => _linuxWorkspacePathBox.Text = value;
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

            if (!DebugHostManagedWslInput.IsSupportedManagedUbuntuDistroName(rawDistro))
            {
                errorMessage = "Managed Ubuntu WSL first-slice support accepts only Ubuntu or Ubuntu-* distro names.";
                return false;
            }

            var distro = rawDistro.Trim();

            if (!DebugHostManagedWslInput.TryNormalizeLinuxWorkspacePath(LinuxWorkspacePath, out workspacePath))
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
        _wslUiClosed = true;
        _wslOperationCancellation?.Cancel();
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
        AppendDebugEntry("reset requested by debug host");

        try
        {
            await ResetControlAndTrackStateAsync();
            _activeSessionId = null;
            _navigationBackStack.Clear();
            UpdateNavigationStatus();
            SetConfigurationEnabled(true);
            _startButton.IsEnabled = true;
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

    internal async Task RefreshManagedWslDistrosAsync()
    {
        var snapshot = CaptureWslInputSnapshot();
        var cancellationToken = StartManagedWslOperation();
        _refreshWslDistrosButton.IsEnabled = false;
        SetSampleStatus("Refreshing managed Ubuntu WSL distro list...");
        try
        {
            var distros = await _managedWslWorkspaceService.DiscoverUbuntuDistroNamesAsync(cancellationToken);
            if (_wslUiClosed || !_configurationEnabled)
            {
                return;
            }

            SetWslDistroOptions(distros);
            if (snapshot.IsCurrent(this) && string.IsNullOrWhiteSpace(WslDistro) && _wslDistroNames.Count > 0)
            {
                WslDistro = _wslDistroNames[0];
            }

            SetSampleStatus(_wslDistroNames.Count == 0
                ? "No supported managed Ubuntu WSL distros were discovered. Type Ubuntu or Ubuntu-* manually if you know the target distro."
                : $"Discovered {_wslDistroNames.Count.ToString(CultureInfo.InvariantCulture)} supported managed Ubuntu WSL distro(s). Manual entry remains available.");
            AppendDebugEntry($"managed WSL distro refresh completed: count={_wslDistroNames.Count.ToString(CultureInfo.InvariantCulture)}");
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            if (_configurationEnabled && !_wslUiClosed)
            {
                SetSampleStatus($"WSL distro refresh failed: {ex.Message} Type Ubuntu or Ubuntu-* manually if needed.");
                AppendDebugEntry($"managed WSL distro refresh failed: {ex.Message}");
            }
        }
        finally
        {
            if (!_wslUiClosed && _configurationEnabled)
            {
                _refreshWslDistrosButton.IsEnabled = true;
            }
        }
    }

    internal async Task BrowseManagedWslWorkspaceAsync()
    {
        var snapshot = CaptureWslInputSnapshot();
        var cancellationToken = StartManagedWslOperation();
        var suggestedUnc = DebugHostWslUncPath.TryCreateSuggestedUnc(snapshot.Distro, snapshot.LinuxWorkspacePath);
        _browseWslWorkspaceButton.IsEnabled = false;
        SetSampleStatus("Opening WSL folder picker. This may start the selected distro through Windows' WSL filesystem provider...");
        try
        {
            var pickResult = await _managedWslWorkspaceService.PickFolderAsync(this, suggestedUnc, cancellationToken);
            if (!snapshot.IsCurrent(this))
            {
                if (_configurationEnabled && !_wslUiClosed)
                {
                    SetSampleStatus("WSL browse result was ignored because the target, distro, or path changed while the picker was open.");
                }

                return;
            }

            if (pickResult.Status != DebugHostWslFolderPickStatus.Picked)
            {
                SetSampleStatus(pickResult.Message ?? "WSL folder browse did not select a path; manual Linux path entry is unchanged.");
                return;
            }

            if (!DebugHostWslUncPath.TryParse(pickResult.LocalPath, out var parsedPath, out var parseError))
            {
                SetSampleStatus(parseError ?? "Selected folder is not a supported WSL UNC path; manual Linux path entry is unchanged.");
                return;
            }

            if (!DebugHostManagedWslInput.IsSupportedManagedUbuntuDistroName(parsedPath.Distro))
            {
                SetSampleStatus("Selected WSL distro is outside first-slice managed Ubuntu support. Choose Ubuntu or Ubuntu-* and type the Linux path manually.");
                return;
            }

            var distroValidation = await _managedWslWorkspaceService.ValidateDistroAsync(parsedPath.Distro, cancellationToken);
            if (!snapshot.IsCurrent(this))
            {
                if (_configurationEnabled && !_wslUiClosed)
                {
                    SetSampleStatus("WSL browse result was ignored because the target, distro, or path changed during distro validation.");
                }

                return;
            }

            if (!distroValidation.IsValid)
            {
                SetSampleStatus(distroValidation.Message ?? "Selected WSL distro is not a valid managed Ubuntu WSL2 distro.");
                return;
            }

            var pathValidation = await _managedWslWorkspaceService.ValidatePathAsync(parsedPath.Distro, parsedPath.LinuxPath, cancellationToken);
            if (!snapshot.IsCurrent(this))
            {
                if (_configurationEnabled && !_wslUiClosed)
                {
                    SetSampleStatus("WSL browse result was ignored because the target, distro, or path changed during path validation.");
                }

                return;
            }

            if (!pathValidation.IsValid || string.IsNullOrWhiteSpace(pathValidation.CanonicalPath))
            {
                SetSampleStatus(pathValidation.Message ?? "Selected WSL workspace path could not be validated; manual Linux path entry is unchanged.");
                return;
            }

            AddWslDistroOption(parsedPath.Distro);
            ManagedUbuntuWslEnabled = true;
            WslDistro = parsedPath.Distro;
            LinuxWorkspacePath = pathValidation.CanonicalPath;
            var warning = string.IsNullOrWhiteSpace(pathValidation.Message) ? string.Empty : $" {pathValidation.Message}";
            SetSampleStatus($"Selected managed WSL workspace {parsedPath.Distro}:{pathValidation.CanonicalPath}.{warning}".TrimEnd());
            AppendDebugEntry(DebugHostDebugLogEntry.CreatePathEntry(
                $"managed WSL browse selected distro '{parsedPath.Distro}' workspace '{pathValidation.CanonicalPath}'",
                pathValidation.CanonicalPath));
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            if (_configurationEnabled && !_wslUiClosed)
            {
                SetSampleStatus($"WSL browse failed: {ex.Message} Manual Linux path entry is unchanged.");
                AppendDebugEntry($"managed WSL browse failed: {ex.Message}");
            }
        }
        finally
        {
            if (!_wslUiClosed && _configurationEnabled)
            {
                _browseWslWorkspaceButton.IsEnabled = true;
            }
        }
    }

    internal async Task CheckManagedWslPathAsync()
    {
        var snapshot = CaptureWslInputSnapshot();
        if (!DebugHostManagedWslInput.IsSupportedManagedUbuntuDistroName(snapshot.Distro))
        {
            SetSampleStatus("Managed Ubuntu WSL first-slice support accepts only Ubuntu or Ubuntu-* distro names.");
            return;
        }

        if (!DebugHostManagedWslInput.TryNormalizeLinuxWorkspacePath(snapshot.LinuxWorkspacePath, out var normalizedPath))
        {
            SetSampleStatus("Linux workspace path must be an absolute Linux path such as /home/user/repo and cannot contain control characters.");
            return;
        }

        var cancellationToken = StartManagedWslOperation();
        _checkWslPathButton.IsEnabled = false;
        SetSampleStatus("Checking managed Ubuntu WSL distro and Linux workspace path...");
        try
        {
            var distroValidation = await _managedWslWorkspaceService.ValidateDistroAsync(snapshot.Distro.Trim(), cancellationToken);
            if (!snapshot.IsCurrent(this))
            {
                if (_configurationEnabled && !_wslUiClosed)
                {
                    SetSampleStatus("WSL path check result was ignored because the target, distro, or path changed during distro validation.");
                }

                return;
            }

            if (!distroValidation.IsValid)
            {
                SetSampleStatus(distroValidation.Message ?? "Selected WSL distro is not a valid managed Ubuntu WSL2 distro.");
                return;
            }

            var pathValidation = await _managedWslWorkspaceService.ValidatePathAsync(snapshot.Distro.Trim(), normalizedPath, cancellationToken);
            if (!snapshot.IsCurrent(this))
            {
                if (_configurationEnabled && !_wslUiClosed)
                {
                    SetSampleStatus("WSL path check result was ignored because the target, distro, or path changed during path validation.");
                }

                return;
            }

            if (!pathValidation.IsValid || string.IsNullOrWhiteSpace(pathValidation.CanonicalPath))
            {
                SetSampleStatus(pathValidation.Message ?? "Linux workspace path could not be validated.");
                return;
            }

            LinuxWorkspacePath = pathValidation.CanonicalPath;
            var warning = string.IsNullOrWhiteSpace(pathValidation.Message) ? string.Empty : $" {pathValidation.Message}";
            SetSampleStatus($"Managed WSL path validated: {snapshot.Distro.Trim()}:{pathValidation.CanonicalPath}.{warning}".TrimEnd());
            AppendDebugEntry(DebugHostDebugLogEntry.CreatePathEntry(
                $"managed WSL path validated for distro '{snapshot.Distro.Trim()}' workspace '{pathValidation.CanonicalPath}'",
                pathValidation.CanonicalPath));
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            if (_configurationEnabled && !_wslUiClosed)
            {
                SetSampleStatus($"WSL path check failed: {ex.Message}");
                AppendDebugEntry($"managed WSL path check failed: {ex.Message}");
            }
        }
        finally
        {
            if (!_wslUiClosed && _configurationEnabled)
            {
                _checkWslPathButton.IsEnabled = true;
            }
        }
    }

    private void WireManagedWslPickerEvents()
    {
        _targetSelector.SelectionChanged += (_, _) => _wslInputRevision++;
        _wslDistroBox.TextChanged += (_, _) =>
        {
            _wslInputRevision++;
            SelectWslDistroOption(_wslDistroBox.Text);
        };
        _linuxWorkspacePathBox.TextChanged += (_, _) => _wslInputRevision++;
        _wslDistroSelector.SelectionChanged += (_, _) =>
        {
            if (_wslDistroSelector.SelectedItem is string distro && !string.IsNullOrWhiteSpace(distro))
            {
                _wslDistroBox.Text = distro;
                SetSampleStatus($"Selected discovered managed Ubuntu WSL distro '{distro}'. Check the Linux path or use Browse WSL before starting.");
            }
        };
    }

    private CancellationToken StartManagedWslOperation()
    {
        _wslOperationCancellation?.Cancel();
        _wslOperationCancellation?.Dispose();
        _wslOperationCancellation = new CancellationTokenSource();
        return _wslOperationCancellation.Token;
    }

    private DebugHostWslInputSnapshot CaptureWslInputSnapshot()
    {
        return new DebugHostWslInputSnapshot(WslDistro, LinuxWorkspacePath, ManagedUbuntuWslEnabled, _wslInputRevision);
    }

    private void SetWslDistroOptions(IEnumerable<string> distros)
    {
        _wslDistroNames.Clear();
        foreach (var distro in distros.Where(DebugHostManagedWslInput.IsSupportedManagedUbuntuDistroName).Distinct(StringComparer.Ordinal))
        {
            _wslDistroNames.Add(distro);
        }

        SelectWslDistroOption(WslDistro);
    }

    private void AddWslDistroOption(string distro)
    {
        if (!DebugHostManagedWslInput.IsSupportedManagedUbuntuDistroName(distro)
            || _wslDistroNames.Contains(distro, StringComparer.Ordinal))
        {
            return;
        }

        _wslDistroNames.Add(distro);
    }

    private void SelectWslDistroOption(string? distro)
    {
        var selectedIndex = -1;
        for (var index = 0; index < _wslDistroNames.Count; index++)
        {
            if (string.Equals(_wslDistroNames[index], distro, StringComparison.Ordinal))
            {
                selectedIndex = index;
                break;
            }
        }

        if (_wslDistroSelector.SelectedIndex != selectedIndex)
        {
            _wslDistroSelector.SelectedIndex = selectedIndex;
        }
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
        _wslInputRevision++;
        _targetSelector.IsEnabled = enabled;
        _workspacePathBox.IsEnabled = enabled;
        _wslDistroBox.IsEnabled = enabled;
        _wslDistroSelector.IsEnabled = enabled;
        _refreshWslDistrosButton.IsEnabled = enabled;
        _linuxWorkspacePathBox.IsEnabled = enabled;
        _browseWslWorkspaceButton.IsEnabled = enabled;
        _checkWslPathButton.IsEnabled = enabled;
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
            _diagnosticsServer = new DebugHostDiagnosticsServer(_diagnosticsSettings, CaptureDiagnosticsAsync, AppendDebugEntry, CaptureDiagnosticWindowsAsync);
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

    private sealed record DebugHostWslInputSnapshot(string Distro, string LinuxWorkspacePath, bool ManagedWslEnabled, int Revision)
    {
        internal bool IsCurrent(MainWindow window)
        {
            return !window._wslUiClosed
                && Revision == window._wslInputRevision
                && ManagedWslEnabled == window.ManagedUbuntuWslEnabled
                && string.Equals(Distro, window.WslDistro, StringComparison.Ordinal)
                && string.Equals(LinuxWorkspacePath, window.LinuxWorkspacePath, StringComparison.Ordinal);
        }
    }

    private enum DebugControlStartupState
    {
        Unstarted,
        Starting,
        Started,
        Reset,
    }
}
