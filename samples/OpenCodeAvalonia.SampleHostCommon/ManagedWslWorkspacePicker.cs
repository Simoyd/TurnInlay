using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.SampleHostCommon;

public sealed record ManagedWslWorkspacePickerValidationResult(bool IsValid, string? Message)
{
    public static ManagedWslWorkspacePickerValidationResult Valid(string? message = null) => new(true, message);

    public static ManagedWslWorkspacePickerValidationResult Invalid(string message) => new(false, message);
}

public sealed record ManagedWslWorkspacePickerPathValidationResult(bool IsValid, string? CanonicalPath, string? Message)
{
    public static ManagedWslWorkspacePickerPathValidationResult Valid(string canonicalPath, string? message = null) => new(true, canonicalPath, message);

    public static ManagedWslWorkspacePickerPathValidationResult Invalid(string message) => new(false, null, message);
}

public sealed record ManagedWslWorkspacePickerResult(string Distro, string LinuxPath, string? Warning, string StatusMessage);

public sealed record ManagedWslDistroRefreshResult(IReadOnlyList<string> DistroNames, string StatusMessage);

public sealed record ManagedWslWorkspacePickerDiagnosticEventArgs(string Message, string? Path = null);

public sealed record ManagedWslWorkspacePickerFolderPickResult(ManagedWslWorkspacePickerFolderPickStatus Status, string? LocalPath, string? Message)
{
    public static ManagedWslWorkspacePickerFolderPickResult Picked(string localPath) => new(ManagedWslWorkspacePickerFolderPickStatus.Picked, localPath, null);

    public static ManagedWslWorkspacePickerFolderPickResult Cancelled() => new(ManagedWslWorkspacePickerFolderPickStatus.Cancelled, null, "Folder selection was cancelled; manual Linux path entry is unchanged.");

    public static ManagedWslWorkspacePickerFolderPickResult Unavailable() => new(ManagedWslWorkspacePickerFolderPickStatus.Unavailable, null, "Folder picker is not available in this host; type the Linux path manually.");

    public static ManagedWslWorkspacePickerFolderPickResult NoLocalPath() => new(ManagedWslWorkspacePickerFolderPickStatus.NoLocalPath, null, "Folder picker returned no filesystem path; manual Linux path entry is unchanged.");

    public static ManagedWslWorkspacePickerFolderPickResult Failed(string message) => new(ManagedWslWorkspacePickerFolderPickStatus.Failed, null, message);
}

public enum ManagedWslWorkspacePickerFolderPickStatus
{
    Picked,
    Cancelled,
    Unavailable,
    NoLocalPath,
    Failed,
}

public interface IManagedWslWorkspacePickerService
{
    Task<IReadOnlyList<string>> DiscoverUbuntuDistroNamesAsync(CancellationToken cancellationToken);

    Task<ManagedWslWorkspacePickerValidationResult> ValidateDistroAsync(string distro, CancellationToken cancellationToken);

    Task<ManagedWslWorkspacePickerPathValidationResult> ValidatePathAsync(string distro, string linuxPath, CancellationToken cancellationToken);

    Task<string?> ResolveDefaultUserHomePathAsync(string distro, CancellationToken cancellationToken);

    Task<ManagedWslWorkspacePickerFolderPickResult> PickFolderAsync(TopLevel? owner, IReadOnlyList<string> suggestedUncPaths, CancellationToken cancellationToken);
}

public sealed class ManagedWslWorkspacePicker : UserControl
{
    private const string DefaultManagedWslDistro = "Ubuntu";

    private readonly ObservableCollection<string> _distroNames = new();
    private readonly TextBox _distroBox;
    private readonly ComboBox _distroSelector;
    private readonly Button _refreshButton;
    private readonly TextBox _linuxWorkspacePathBox;
    private readonly Button _browseButton;
    private readonly Button _checkButton;
    private readonly TextBlock _statusText;
    private int _inputRevision;
    private bool _configurationEnabled = true;
    private bool _closed;
    private CancellationTokenSource? _operationCancellation;

    public ManagedWslWorkspacePicker()
    {
        Service = new DefaultManagedWslWorkspacePickerService();

        _distroBox = CreateTextBox(
            "WslDistroBox",
            "Ubuntu WSL distro",
            "Ubuntu",
            "Installed Ubuntu WSL2 distro to use for managed Ubuntu WSL startup. First-slice support accepts Ubuntu or Ubuntu-* names.");
        _distroSelector = new ComboBox
        {
            Name = "WslDistroSelector",
            MinHeight = 32,
            ItemsSource = _distroNames,
        };
        SetAutomation(_distroSelector, "Discovered Ubuntu WSL distro", "Choose a discovered managed Ubuntu WSL distro. Manual typing remains supported.");
        _refreshButton = CreateButton("RefreshWslDistrosButton", "Refresh", "Refresh WSL distros", "Discover installed Ubuntu or Ubuntu-* WSL2 distros without starting the OpenCode sidecar.");
        _linuxWorkspacePathBox = CreateTextBox(
            "LinuxWorkspacePathBox",
            "Linux workspace path",
            "/home/user/repo",
            "Absolute Linux path inside the selected Ubuntu distro. /mnt/<drive> is allowed but runs from WSL against a mounted Windows filesystem.");
        _browseButton = CreateButton("BrowseWslWorkspaceButton", "Browse WSL...", "Browse WSL workspace", "Open the platform folder picker at a best-effort WSL UNC location, then convert the selected WSL UNC path back to a Linux path.");
        _checkButton = CreateButton("CheckWslPathButton", "Check path", "Check WSL workspace path", "Validate the selected Ubuntu distro and Linux workspace path through WSL without starting the OpenCode sidecar.");
        _statusText = new TextBlock
        {
            Name = "ManagedWslPickerStatusText",
            TextWrapping = Avalonia.Media.TextWrapping.Wrap,
            Text = "Manual distro and Linux path entry remains available.",
        };
        SetAutomation(_statusText, "Managed WSL picker status", "Shows refresh, browse, check, warning, and stale-result status for the managed WSL picker.");

        _distroBox.Text = DefaultManagedWslDistro;
        _linuxWorkspacePathBox.Text = "/home/user/repo";
        Content = BuildContent();
        WireEvents();
    }

    public event EventHandler<string>? StatusChanged;

    public event EventHandler<ManagedWslDistroRefreshResult>? DistroRefreshCompleted;

    public event EventHandler<ManagedWslWorkspacePickerResult>? WorkspaceSelected;

    public event EventHandler<ManagedWslWorkspacePickerResult>? PathValidated;

    public event EventHandler<ManagedWslWorkspacePickerDiagnosticEventArgs>? DiagnosticRequested;

    public IManagedWslWorkspacePickerService Service { get; set; }

    public string Distro
    {
        get => _distroBox.Text ?? string.Empty;
        set
        {
            _distroBox.Text = value;
            SelectDistroOption(value);
        }
    }

    public IReadOnlyList<string> DistroOptions => _distroNames;

    public string LinuxWorkspacePath
    {
        get => _linuxWorkspacePathBox.Text ?? string.Empty;
        set => _linuxWorkspacePathBox.Text = value;
    }

    public bool ConfigurationEnabled
    {
        get => _configurationEnabled;
        set
        {
            if (_configurationEnabled == value)
            {
                return;
            }

            _configurationEnabled = value;
            InvalidatePendingOperations();
            SetControlsEnabled(value);
        }
    }

    public void InvalidatePendingOperations()
    {
        _inputRevision++;
    }

    public void ClosePicker()
    {
        _closed = true;
        _operationCancellation?.Cancel();
    }

    public async Task<ManagedWslDistroRefreshResult?> RefreshDistrosAsync()
    {
        var snapshot = CaptureSnapshot();
        var cancellationToken = StartOperation();
        _refreshButton.IsEnabled = false;
        SetStatus("Refreshing managed Ubuntu WSL distro list...");
        try
        {
            var distros = await Service.DiscoverUbuntuDistroNamesAsync(cancellationToken).ConfigureAwait(true);
            if (_closed || !ConfigurationEnabled)
            {
                return null;
            }

            SetDistroOptions(distros);
            if (snapshot.IsCurrent(this) && string.IsNullOrWhiteSpace(Distro) && _distroNames.Count > 0)
            {
                Distro = _distroNames[0];
            }

            var statusMessage = _distroNames.Count == 0
                ? "No supported managed Ubuntu WSL distros were discovered. Type Ubuntu or Ubuntu-* manually if you know the target distro."
                : $"Discovered {_distroNames.Count.ToString(CultureInfo.InvariantCulture)} supported managed Ubuntu WSL distro(s). Manual entry remains available.";
            SetStatus(statusMessage);
            var result = new ManagedWslDistroRefreshResult(_distroNames.ToArray(), statusMessage);
            DistroRefreshCompleted?.Invoke(this, result);
            return result;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (Exception ex)
        {
            if (ConfigurationEnabled && !_closed)
            {
                var message = $"WSL distro refresh failed: {ex.Message} Type Ubuntu or Ubuntu-* manually if needed.";
                SetStatus(message);
                DiagnosticRequested?.Invoke(this, new ManagedWslWorkspacePickerDiagnosticEventArgs($"managed WSL distro refresh failed: {ex.Message}"));
            }

            return null;
        }
        finally
        {
            if (!_closed && ConfigurationEnabled)
            {
                _refreshButton.IsEnabled = true;
            }
        }
    }

    public async Task<ManagedWslWorkspacePickerResult?> BrowseWorkspaceAsync()
    {
        var snapshot = CaptureSnapshot();
        var cancellationToken = StartOperation();
        _browseButton.IsEnabled = false;
        SetStatus("Opening WSL folder picker. This may start the selected distro through Windows' WSL filesystem provider...");
        try
        {
            var suggestedUncPaths = await ResolveWslBrowseStartCandidatesAsync(snapshot, cancellationToken).ConfigureAwait(true);
            if (!snapshot.IsCurrent(this))
            {
                SetIgnoredStatus("WSL browse was cancelled because the target, distro, or path changed while resolving the default WSL home.");
                return null;
            }

            var pickResult = await Service.PickFolderAsync(TopLevel.GetTopLevel(this), suggestedUncPaths, cancellationToken).ConfigureAwait(true);
            if (!snapshot.IsCurrent(this))
            {
                SetIgnoredStatus("WSL browse result was ignored because the target, distro, or path changed while the picker was open.");
                return null;
            }

            if (pickResult.Status != ManagedWslWorkspacePickerFolderPickStatus.Picked)
            {
                SetStatus(pickResult.Message ?? "WSL folder browse did not select a path; manual Linux path entry is unchanged.");
                return null;
            }

            if (!OpenCodeWslUncPath.TryParse(pickResult.LocalPath, out var parsedPath, out var parseError))
            {
                SetStatus(parseError ?? "Selected folder is not a supported WSL UNC path; manual Linux path entry is unchanged.");
                return null;
            }

            if (!OpenCodeManagedWslWorkspaceInput.IsSupportedManagedUbuntuDistroName(parsedPath.Distro))
            {
                SetStatus("Selected WSL distro is outside first-slice managed Ubuntu support. Choose Ubuntu or Ubuntu-* and type the Linux path manually.");
                return null;
            }

            var distroValidation = await Service.ValidateDistroAsync(parsedPath.Distro, cancellationToken).ConfigureAwait(true);
            if (!snapshot.IsCurrent(this))
            {
                SetIgnoredStatus("WSL browse result was ignored because the target, distro, or path changed during distro validation.");
                return null;
            }

            if (!distroValidation.IsValid)
            {
                SetStatus(distroValidation.Message ?? "Selected WSL distro is not a valid managed Ubuntu WSL2 distro.");
                return null;
            }

            var pathValidation = await Service.ValidatePathAsync(parsedPath.Distro, parsedPath.LinuxPath, cancellationToken).ConfigureAwait(true);
            if (!snapshot.IsCurrent(this))
            {
                SetIgnoredStatus("WSL browse result was ignored because the target, distro, or path changed during path validation.");
                return null;
            }

            if (!pathValidation.IsValid || string.IsNullOrWhiteSpace(pathValidation.CanonicalPath))
            {
                SetStatus(pathValidation.Message ?? "Selected WSL workspace path could not be validated; manual Linux path entry is unchanged.");
                return null;
            }

            AddDistroOption(parsedPath.Distro);
            Distro = parsedPath.Distro;
            LinuxWorkspacePath = pathValidation.CanonicalPath;
            var warning = string.IsNullOrWhiteSpace(pathValidation.Message) ? string.Empty : $" {pathValidation.Message}";
            var statusMessage = $"Selected managed WSL workspace {parsedPath.Distro}:{pathValidation.CanonicalPath}.{warning}".TrimEnd();
            SetStatus(statusMessage);
            var result = new ManagedWslWorkspacePickerResult(parsedPath.Distro, pathValidation.CanonicalPath, pathValidation.Message, statusMessage);
            WorkspaceSelected?.Invoke(this, result);
            DiagnosticRequested?.Invoke(this, new ManagedWslWorkspacePickerDiagnosticEventArgs($"managed WSL browse selected distro '{parsedPath.Distro}' workspace '{pathValidation.CanonicalPath}'", pathValidation.CanonicalPath));
            return result;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (Exception ex)
        {
            if (ConfigurationEnabled && !_closed)
            {
                SetStatus($"WSL browse failed: {ex.Message} Manual Linux path entry is unchanged.");
                DiagnosticRequested?.Invoke(this, new ManagedWslWorkspacePickerDiagnosticEventArgs($"managed WSL browse failed: {ex.Message}"));
            }

            return null;
        }
        finally
        {
            if (!_closed && ConfigurationEnabled)
            {
                _browseButton.IsEnabled = true;
            }
        }
    }

    private async Task<IReadOnlyList<string>> ResolveWslBrowseStartCandidatesAsync(ManagedWslPickerSnapshot snapshot, CancellationToken cancellationToken)
    {
        var candidates = new List<string>(capacity: 2);
        AddSuggestedUncCandidate(candidates, snapshot.Distro, snapshot.LinuxWorkspacePath);

        var homePath = await Service.ResolveDefaultUserHomePathAsync(snapshot.Distro, cancellationToken).ConfigureAwait(true);
        AddSuggestedUncCandidate(candidates, snapshot.Distro, homePath);

        return candidates;
    }

    private static void AddSuggestedUncCandidate(List<string> candidates, string distro, string? linuxPath)
    {
        var uncPath = OpenCodeWslUncPath.TryCreateSuggestedUnc(distro, linuxPath);
        if (uncPath is not null && !candidates.Contains(uncPath, StringComparer.OrdinalIgnoreCase))
        {
            candidates.Add(uncPath);
        }
    }

    public async Task<ManagedWslWorkspacePickerResult?> CheckPathAsync()
    {
        var snapshot = CaptureSnapshot();
        if (!OpenCodeManagedWslWorkspaceInput.IsSupportedManagedUbuntuDistroName(snapshot.Distro))
        {
            SetStatus("Managed Ubuntu WSL first-slice support accepts only Ubuntu or Ubuntu-* distro names.");
            return null;
        }

        if (!OpenCodeManagedWslWorkspaceInput.TryNormalizeLinuxWorkspacePath(snapshot.LinuxWorkspacePath, out var normalizedPath))
        {
            SetStatus("Linux workspace path must be an absolute Linux path such as /home/user/repo and cannot contain control characters.");
            return null;
        }

        var cancellationToken = StartOperation();
        _checkButton.IsEnabled = false;
        SetStatus("Checking managed Ubuntu WSL distro and Linux workspace path...");
        try
        {
            var distro = snapshot.Distro.Trim();
            var distroValidation = await Service.ValidateDistroAsync(distro, cancellationToken).ConfigureAwait(true);
            if (!snapshot.IsCurrent(this))
            {
                SetIgnoredStatus("WSL path check result was ignored because the target, distro, or path changed during distro validation.");
                return null;
            }

            if (!distroValidation.IsValid)
            {
                SetStatus(distroValidation.Message ?? "Selected WSL distro is not a valid managed Ubuntu WSL2 distro.");
                return null;
            }

            var pathValidation = await Service.ValidatePathAsync(distro, normalizedPath, cancellationToken).ConfigureAwait(true);
            if (!snapshot.IsCurrent(this))
            {
                SetIgnoredStatus("WSL path check result was ignored because the target, distro, or path changed during path validation.");
                return null;
            }

            if (!pathValidation.IsValid || string.IsNullOrWhiteSpace(pathValidation.CanonicalPath))
            {
                SetStatus(pathValidation.Message ?? "Linux workspace path could not be validated.");
                return null;
            }

            LinuxWorkspacePath = pathValidation.CanonicalPath;
            var warning = string.IsNullOrWhiteSpace(pathValidation.Message) ? string.Empty : $" {pathValidation.Message}";
            var statusMessage = $"Managed WSL path validated: {distro}:{pathValidation.CanonicalPath}.{warning}".TrimEnd();
            SetStatus(statusMessage);
            var result = new ManagedWslWorkspacePickerResult(distro, pathValidation.CanonicalPath, pathValidation.Message, statusMessage);
            PathValidated?.Invoke(this, result);
            DiagnosticRequested?.Invoke(this, new ManagedWslWorkspacePickerDiagnosticEventArgs($"managed WSL path validated for distro '{distro}' workspace '{pathValidation.CanonicalPath}'", pathValidation.CanonicalPath));
            return result;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (Exception ex)
        {
            if (ConfigurationEnabled && !_closed)
            {
                SetStatus($"WSL path check failed: {ex.Message}");
                DiagnosticRequested?.Invoke(this, new ManagedWslWorkspacePickerDiagnosticEventArgs($"managed WSL path check failed: {ex.Message}"));
            }

            return null;
        }
        finally
        {
            if (!_closed && ConfigurationEnabled)
            {
                _checkButton.IsEnabled = true;
            }
        }
    }

    private Control BuildContent()
    {
        var distroGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,140,92"),
            ColumnSpacing = 8,
        };
        distroGrid.Children.Add(_distroBox);
        Grid.SetColumn(_distroSelector, 1);
        distroGrid.Children.Add(_distroSelector);
        Grid.SetColumn(_refreshButton, 2);
        distroGrid.Children.Add(_refreshButton);

        var pathGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,92,92"),
            ColumnSpacing = 8,
        };
        pathGrid.Children.Add(_linuxWorkspacePathBox);
        Grid.SetColumn(_browseButton, 1);
        pathGrid.Children.Add(_browseButton);
        Grid.SetColumn(_checkButton, 2);
        pathGrid.Children.Add(_checkButton);

        return new StackPanel
        {
            Spacing = 8,
            Children =
            {
                new TextBlock { Text = "Ubuntu WSL distro" },
                distroGrid,
                new TextBlock { Text = "Linux workspace path" },
                pathGrid,
                new TextBlock
                {
                    Classes = { "helper-copy" },
                    TextWrapping = Avalonia.Media.TextWrapping.Wrap,
                    Text = "Browse WSL is optional and may start the selected distro through Windows' WSL filesystem provider. Manual distro and Linux path entry remains the stable fallback until Windows picker proof is recorded.",
                },
                _statusText,
            },
        };
    }

    private void WireEvents()
    {
        _distroBox.TextChanged += (_, _) =>
        {
            _inputRevision++;
            SelectDistroOption(_distroBox.Text);
        };
        _linuxWorkspacePathBox.TextChanged += (_, _) => _inputRevision++;
        _distroSelector.SelectionChanged += (_, _) =>
        {
            if (_distroSelector.SelectedItem is string distro && !string.IsNullOrWhiteSpace(distro))
            {
                _distroBox.Text = distro;
                SetStatus($"Selected discovered managed Ubuntu WSL distro '{distro}'. Check the Linux path or use Browse WSL before starting.");
            }
        };
        _refreshButton.Click += async (_, _) => await RefreshDistrosAsync().ConfigureAwait(true);
        _browseButton.Click += async (_, _) => await BrowseWorkspaceAsync().ConfigureAwait(true);
        _checkButton.Click += async (_, _) => await CheckPathAsync().ConfigureAwait(true);
    }

    private ManagedWslPickerSnapshot CaptureSnapshot()
    {
        return new ManagedWslPickerSnapshot(Distro, LinuxWorkspacePath, _inputRevision);
    }

    private CancellationToken StartOperation()
    {
        _operationCancellation?.Cancel();
        _operationCancellation?.Dispose();
        _operationCancellation = new CancellationTokenSource();
        return _operationCancellation.Token;
    }

    private void SetDistroOptions(IEnumerable<string> distros)
    {
        _distroNames.Clear();
        foreach (var distro in distros.Where(OpenCodeManagedWslWorkspaceInput.IsSupportedManagedUbuntuDistroName).Distinct(StringComparer.Ordinal))
        {
            _distroNames.Add(distro);
        }

        SelectDistroOption(Distro);
    }

    private void AddDistroOption(string distro)
    {
        if (!OpenCodeManagedWslWorkspaceInput.IsSupportedManagedUbuntuDistroName(distro)
            || _distroNames.Contains(distro, StringComparer.Ordinal))
        {
            return;
        }

        _distroNames.Add(distro);
    }

    private void SelectDistroOption(string? distro)
    {
        var selectedIndex = -1;
        for (var index = 0; index < _distroNames.Count; index++)
        {
            if (string.Equals(_distroNames[index], distro, StringComparison.Ordinal))
            {
                selectedIndex = index;
                break;
            }
        }

        if (_distroSelector.SelectedIndex != selectedIndex)
        {
            _distroSelector.SelectedIndex = selectedIndex;
        }
    }

    private void SetControlsEnabled(bool enabled)
    {
        _distroBox.IsEnabled = enabled;
        _distroSelector.IsEnabled = enabled;
        _refreshButton.IsEnabled = enabled;
        _linuxWorkspacePathBox.IsEnabled = enabled;
        _browseButton.IsEnabled = enabled;
        _checkButton.IsEnabled = enabled;
    }

    private void SetIgnoredStatus(string message)
    {
        if (ConfigurationEnabled && !_closed)
        {
            SetStatus(message);
        }
    }

    private void SetStatus(string message)
    {
        _statusText.Text = message;
        StatusChanged?.Invoke(this, message);
    }

    private static TextBox CreateTextBox(string name, string automationName, string placeholderText, string helpText)
    {
        var textBox = new TextBox
        {
            Name = name,
            Classes = { "debug-input" },
            PlaceholderText = placeholderText,
        };
        SetAutomation(textBox, automationName, helpText);
        return textBox;
    }

    private static Button CreateButton(string name, string content, string automationName, string helpText)
    {
        var button = new Button
        {
            Name = name,
            Classes = { "debug-action" },
            Content = content,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        SetAutomation(button, automationName, helpText);
        return button;
    }

    private static void SetAutomation(Control control, string name, string helpText)
    {
        AutomationProperties.SetName(control, name);
        AutomationProperties.SetHelpText(control, helpText);
        ToolTip.SetTip(control, helpText);
    }

    private sealed record ManagedWslPickerSnapshot(string Distro, string LinuxWorkspacePath, int Revision)
    {
        internal bool IsCurrent(ManagedWslWorkspacePicker picker)
        {
            return !picker._closed
                && picker.ConfigurationEnabled
                && Revision == picker._inputRevision
                && string.Equals(Distro, picker.Distro, StringComparison.Ordinal)
                && string.Equals(LinuxWorkspacePath, picker.LinuxWorkspacePath, StringComparison.Ordinal);
        }
    }
}

public sealed class DefaultManagedWslWorkspacePickerService : IManagedWslWorkspacePickerService
{
    private readonly OpenCodeManagedWslWorkspaceService _runtimeService;
    private readonly ManagedWslWorkspaceFolderPicker _folderPicker;

    public DefaultManagedWslWorkspacePickerService()
        : this(new OpenCodeManagedWslWorkspaceService(), new ManagedWslWorkspaceFolderPicker())
    {
    }

    internal DefaultManagedWslWorkspacePickerService(OpenCodeManagedWslWorkspaceService runtimeService, ManagedWslWorkspaceFolderPicker folderPicker)
    {
        _runtimeService = runtimeService;
        _folderPicker = folderPicker;
    }

    public Task<IReadOnlyList<string>> DiscoverUbuntuDistroNamesAsync(CancellationToken cancellationToken)
    {
        return _runtimeService.DiscoverUbuntuDistroNamesAsync(cancellationToken);
    }

    public async Task<ManagedWslWorkspacePickerValidationResult> ValidateDistroAsync(string distro, CancellationToken cancellationToken)
    {
        var result = await _runtimeService.ValidateDistroAsync(distro, cancellationToken).ConfigureAwait(false);
        return new ManagedWslWorkspacePickerValidationResult(result.IsValid, result.Message);
    }

    public async Task<ManagedWslWorkspacePickerPathValidationResult> ValidatePathAsync(string distro, string linuxPath, CancellationToken cancellationToken)
    {
        var result = await _runtimeService.ValidatePathAsync(distro, linuxPath, cancellationToken).ConfigureAwait(false);
        return new ManagedWslWorkspacePickerPathValidationResult(result.IsValid, result.CanonicalPath, result.Message);
    }

    public async Task<string?> ResolveDefaultUserHomePathAsync(string distro, CancellationToken cancellationToken)
    {
        var result = await _runtimeService.ResolveDefaultUserHomePathAsync(distro, cancellationToken).ConfigureAwait(false);
        return result.IsValid ? result.HomePath : null;
    }

    public Task<ManagedWslWorkspacePickerFolderPickResult> PickFolderAsync(TopLevel? owner, IReadOnlyList<string> suggestedUncPaths, CancellationToken cancellationToken)
    {
        return _folderPicker.PickFolderAsync(owner, suggestedUncPaths, cancellationToken);
    }
}

internal sealed class ManagedWslWorkspaceFolderPicker
{
    internal async Task<ManagedWslWorkspacePickerFolderPickResult> PickFolderAsync(TopLevel? owner, IReadOnlyList<string> suggestedUncPaths, CancellationToken cancellationToken)
    {
        var storageProvider = owner?.StorageProvider;
        if (storageProvider is null || !storageProvider.CanPickFolder)
        {
            return ManagedWslWorkspacePickerFolderPickResult.Unavailable();
        }

        try
        {
            var options = new FolderPickerOpenOptions
            {
                Title = "Select WSL workspace folder",
                AllowMultiple = false,
            };

            foreach (var suggestedUncPath in suggestedUncPaths.Where(path => !string.IsNullOrWhiteSpace(path)).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                try
                {
                    options.SuggestedStartLocation = await storageProvider.TryGetFolderFromPathAsync(suggestedUncPath).ConfigureAwait(true);
                    if (options.SuggestedStartLocation is not null)
                    {
                        break;
                    }
                }
                catch
                {
                }
            }

            if (options.SuggestedStartLocation is null)
            {
                return ManagedWslWorkspacePickerFolderPickResult.Failed("Unable to resolve a WSL start folder for the selected distro. Manual Linux path entry is unchanged.");
            }

            var folders = await storageProvider.OpenFolderPickerAsync(options).ConfigureAwait(true);
            cancellationToken.ThrowIfCancellationRequested();
            var path = folders.FirstOrDefault()?.TryGetLocalPath();
            if (string.IsNullOrWhiteSpace(path))
            {
                return folders.Count == 0 ? ManagedWslWorkspacePickerFolderPickResult.Cancelled() : ManagedWslWorkspacePickerFolderPickResult.NoLocalPath();
            }

            return ManagedWslWorkspacePickerFolderPickResult.Picked(path);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return ManagedWslWorkspacePickerFolderPickResult.Failed($"Folder picker failed: {ex.Message} Manual Linux path entry is unchanged.");
        }
    }
}
