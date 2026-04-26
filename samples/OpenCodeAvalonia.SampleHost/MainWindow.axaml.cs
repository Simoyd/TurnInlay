using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using OpenCodeAvalonia.Controls;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.SampleHost;

public partial class MainWindow : Window
{
    private const int MaxDebugEntries = 300;

    private readonly ObservableCollection<string> _debugEntries = new();
    private readonly OpenCodeModelSelection? _startupModel;
    private readonly TextBox _workspacePathBox;
    private readonly TextBox _storageRootBox;
    private readonly CheckBox _autosaveCheckBox;
    private readonly CheckBox _hostDialogRoutingCheckBox;
    private readonly TextBlock _sampleStatusText;
    private readonly TextBlock _navigationStatusText;
    private readonly Button _startButton;
    private readonly Button _resetButton;
    private readonly Button _backButton;
    private readonly ListBox _debugLogList;
    private readonly Stack<string> _navigationBackStack = new();
    private string? _activeSessionId;

    public MainWindow()
        : this(SampleHostSettings.CreateDefault())
    {
    }

    public MainWindow(SampleHostSettings settings)
    {
        InitializeComponent();
        _startupModel = settings.PreferredModel;

        ControlSurface = this.FindControl<OpenCodeControl>("OpenCodeSurface") ?? throw new InvalidOperationException("OpenCodeSurface was not found.");
        _workspacePathBox = this.FindControl<TextBox>("WorkspacePathBox") ?? throw new InvalidOperationException("WorkspacePathBox was not found.");
        _storageRootBox = this.FindControl<TextBox>("StorageRootBox") ?? throw new InvalidOperationException("StorageRootBox was not found.");
        _autosaveCheckBox = this.FindControl<CheckBox>("AutosaveCheckBox") ?? throw new InvalidOperationException("AutosaveCheckBox was not found.");
        _hostDialogRoutingCheckBox = this.FindControl<CheckBox>("HostDialogRoutingCheckBox") ?? throw new InvalidOperationException("HostDialogRoutingCheckBox was not found.");
        _sampleStatusText = this.FindControl<TextBlock>("SampleStatusText") ?? throw new InvalidOperationException("SampleStatusText was not found.");
        _navigationStatusText = this.FindControl<TextBlock>("NavigationStatusText") ?? throw new InvalidOperationException("NavigationStatusText was not found.");
        _startButton = this.FindControl<Button>("StartButton") ?? throw new InvalidOperationException("StartButton was not found.");
        _resetButton = this.FindControl<Button>("ResetButton") ?? throw new InvalidOperationException("ResetButton was not found.");
        _backButton = this.FindControl<Button>("BackButton") ?? throw new InvalidOperationException("BackButton was not found.");
        _debugLogList = this.FindControl<ListBox>("DebugLogList") ?? throw new InvalidOperationException("DebugLogList was not found.");

        HostBridge = new SampleHostBridge(() => this, AppendDebugEntry);
        ControlSurface.HostBridge = HostBridge;
        ControlSurface.PlaceholderText = "Type a smoke-test prompt for the active workspace";

        _workspacePathBox.Text = settings.WorkspacePath;
        _storageRootBox.Text = settings.StorageRoot;
        _autosaveCheckBox.IsChecked = settings.AutosaveEnabled;
        _hostDialogRoutingCheckBox.IsChecked = false;
        _debugLogList.ItemsSource = _debugEntries;
        _resetButton.IsEnabled = false;
        _backButton.IsEnabled = false;

        WireControlEvents();
        AppendDebugEntry("sample host initialized; no runtime started yet");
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

    public bool TryConfigureControlForStart(out string? errorMessage, string? existingSessionId = null)
    {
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

        ControlSurface.RuntimeConfiguration = new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspacePath,
            ExistingSessionId = string.IsNullOrWhiteSpace(existingSessionId) ? null : existingSessionId.Trim(),
            PreferredModel = _startupModel,
        };

        if (AutosaveEnabled)
        {
            string storageRoot;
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

            ControlSurface.StorageRoot = storageRoot;
            ControlSurface.PersistenceOptions = new OpenCodePersistenceOptions
            {
                Enabled = true,
                AutosaveEnabled = true,
                MaxAutosaveSnapshots = 1,
            };
        }
        else
        {
            ControlSurface.StorageRoot = null;
            ControlSurface.PersistenceOptions = OpenCodePersistenceOptions.Disabled;
        }

        ControlSurface.HostBridge = HostBridge;
        ControlSurface.RoutePendingRequestsToHostBridge = HostDialogRoutingEnabled;
        WorkspacePath = workspacePath;
        return true;
    }

    private async void OnStartClick(object? sender, RoutedEventArgs e)
    {
        if (!TryConfigureControlForStart(out var errorMessage))
        {
            SetSampleStatus(errorMessage ?? "Sample configuration is invalid.");
            AppendDebugEntry(errorMessage ?? "sample configuration rejected");
            return;
        }

        SetConfigurationEnabled(false);
        _startButton.IsEnabled = false;
        _resetButton.IsEnabled = false;
        SetSampleStatus("Initializing built-in runtime path...");
        AppendDebugEntry($"initializing control for workspace '{ControlSurface.RuntimeConfiguration?.WorkspacePath}' with model '{ControlSurface.RuntimeConfiguration?.PreferredModel}'");

        try
        {
            await ControlSurface.StartAsync();
            _activeSessionId = ControlSurface.ActiveSessionId;
            UpdateNavigationStatus();
            SetSampleStatus("Control initialized. The first prompt, slash command, or shell command creates the OpenCode session.");
            AppendDebugEntry(_activeSessionId is null ? "control runtime initialization completed without an active session" : $"control start attached active session: {_activeSessionId}");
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
        _resetButton.IsEnabled = false;
        SetSampleStatus("Resetting control...");
        AppendDebugEntry("reset requested by sample host");

        try
        {
            await ControlSurface.ResetAsync();
            _activeSessionId = null;
            _navigationBackStack.Clear();
            UpdateNavigationStatus();
            SetConfigurationEnabled(true);
            _startButton.IsEnabled = true;
            SetSampleStatus("Reset complete. Adjust sample settings and start again.");
            AppendDebugEntry("control reset completed");
        }
        catch (Exception ex)
        {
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
            _resetButton.IsEnabled = true;
            UpdateNavigationStatus();
        }
    }

    private void SetConfigurationEnabled(bool enabled)
    {
        _workspacePathBox.IsEnabled = enabled;
        _storageRootBox.IsEnabled = enabled;
        _autosaveCheckBox.IsEnabled = enabled;
        _hostDialogRoutingCheckBox.IsEnabled = enabled;
        _backButton.IsEnabled = !enabled && _navigationBackStack.Count > 0;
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
        return ControlSurface.ResetAsync();
    }

    protected virtual Task StartControlForNavigationAsync()
    {
        return ControlSurface.StartAsync();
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
}
