using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Avalonia.Threading;

namespace OpenCodeAvalonia.Controls;

public partial class OpenCodeControl
{
    private bool CanApplyWorkspaceChange()
    {
        return StartupMode == OpenCodeControlStartupMode.Automatic
               && Session is null
               && !_workspaceOperationInProgress
               && !_viewModel.IsStarting
               && !HasRecordedUserMessage
               && (_activeSession is null || (_ownsSession && !_activeSession.IsBusy));
    }

    private bool IsWorkspaceControlledByHost()
    {
        return StartupMode == OpenCodeControlStartupMode.HostManaged
               || Session is not null
               || (_activeSession is not null && !_ownsSession);
    }

    private string GetWorkspaceChangeUnavailableMessage()
    {
        return IsWorkspaceControlledByHost()
            ? "Workspace is controlled by the host-provided session."
            : "Workspace changes are available only before recorded user content.";
    }

    private void UpdateWorkspaceMenuState()
    {
        var canApply = CanApplyWorkspaceChange();
        var hostControlled = IsWorkspaceControlledByHost();
        _workspaceSelector.CurrentPath = WorkspacePath;
        _workspaceSelector.IsEditing = !hostControlled && _workspaceEditorOpen;
        _workspaceSelector.CanChange = canApply;
        _workspaceSelector.CanUseHome = canApply;
        _workspaceSelector.CanBrowse = CanUseWorkspaceFolderPicker(canApply, TopLevel.GetTopLevel(this)?.StorageProvider.CanPickFolder == true);
        _workspaceSelector.CanApply = canApply && _workspaceEditorOpen;
        _workspaceSelector.CanCancel = !_workspaceOperationInProgress;

        if (hostControlled)
        {
            SetWorkspaceSelectorStatus("Workspace is controlled by the host-provided session.", isError: false);
            return;
        }

        if (_workspaceMenuStatusIsError && !string.IsNullOrWhiteSpace(_workspaceMenuStatusText))
        {
            SetWorkspaceSelectorStatus(_workspaceMenuStatusText, isError: true);
            return;
        }

        if (_viewModel.HasError)
        {
            var status = string.IsNullOrWhiteSpace(_viewModel.StatusText) ? "Startup failed" : _viewModel.StatusText;
            SetWorkspaceSelectorStatus($"{status}: {_viewModel.ErrorText} Change workspace before sending again, or restart the host if the built-in runtime is fail-stopped.", isError: true);
            return;
        }

        if (HasRecordedUserMessage)
        {
            SetWorkspaceSelectorStatus("Workspace changes are disabled after a user message is recorded.", isError: false);
            return;
        }

        SetWorkspaceSelectorStatus(
            string.IsNullOrWhiteSpace(_workspaceMenuStatusText)
                ? "Automatic startup uses this workspace for the built-in runtime."
                : _workspaceMenuStatusText,
            _workspaceMenuStatusIsError);
    }

    private void SetWorkspaceMenuStatus(string statusText, bool isError = false)
    {
        _workspaceMenuStatusText = statusText;
        _workspaceMenuStatusIsError = isError;
        SetWorkspaceSelectorStatus(statusText, isError);
    }

    private void SetWorkspaceSelectorStatus(string statusText, bool isError)
    {
        _workspaceSelector.StatusText = statusText;
        _workspaceSelector.IsStatusError = isError;
    }

    internal static bool CanUseWorkspaceFolderPicker(bool canApply, bool canPickFolder)
    {
        return canApply && canPickFolder;
    }

    private void OnWorkspaceChangeClick(object? sender, EventArgs e)
    {
        if (!CanApplyWorkspaceChange())
        {
            SetWorkspaceMenuStatus(GetWorkspaceChangeUnavailableMessage(), isError: true);
            return;
        }

        _workspaceEditorOpen = true;
        if (string.IsNullOrWhiteSpace(_workspaceSelector.EditorPath))
        {
            _workspaceSelector.EditorPath = WorkspacePath;
        }

        SetWorkspaceMenuStatus("Enter an existing local directory, then apply.");
        ApplyPropertyState();
        _workspaceSelector.FocusEditor();
    }

    private void OnWorkspaceHomeClick(object? sender, EventArgs e)
    {
        _workspaceSelector.EditorPath = ResolveDefaultWorkspacePath();
        SetWorkspaceMenuStatus("Home workspace selected. Apply to switch.");
        _workspaceSelector.FocusEditor();
    }

    private async void OnWorkspaceBrowseClick(object? sender, EventArgs e)
    {
        var lifecycleVersion = Interlocked.Read(ref _lifecycleVersion);
        var storageProvider = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (storageProvider is null || !storageProvider.CanPickFolder)
        {
            SetWorkspaceMenuStatus("Folder picker is not available in this host.", isError: true);
            return;
        }

        try
        {
            var folders = await storageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = "Select OpenCode workspace",
                AllowMultiple = false,
                SuggestedStartLocation = await OpenCodeStoragePickerStartLocations.ResolveExistingDirectoryStartLocationAsync(storageProvider, _workspaceSelector.EditorPath).ConfigureAwait(true),
            });

            if (lifecycleVersion != Interlocked.Read(ref _lifecycleVersion)) return;
            var path = folders.FirstOrDefault()?.TryGetLocalPath();
            if (!string.IsNullOrWhiteSpace(path))
            {
                _workspaceSelector.EditorPath = path;
                SetWorkspaceMenuStatus("Workspace selected. Apply to switch.");
            }
        }
        catch (Exception ex)
        {
            if (lifecycleVersion != Interlocked.Read(ref _lifecycleVersion)) return;
            SetWorkspaceMenuStatus($"Folder picker failed: {ex.Message} Enter an existing local directory path, or try Browse again.", isError: true);
            RaiseError(ex, () => lifecycleVersion == Interlocked.Read(ref _lifecycleVersion));
        }
    }

    private void OnWorkspaceCancelClick(object? sender, EventArgs e)
    {
        _workspaceEditorOpen = false;
        _workspaceSelector.EditorPath = WorkspacePath;
        SetWorkspaceMenuStatus("Automatic startup uses this workspace for the built-in runtime.");
        ApplyPropertyState();
    }

    private void OnWorkspaceApplyClick(object? sender, EventArgs e)
    {
        RunUiAction(ApplyWorkspacePathAsync);
    }

    private async Task ApplyWorkspacePathAsync()
    {
        if (!CanApplyWorkspaceChange())
        {
            SetWorkspaceMenuStatus(GetWorkspaceChangeUnavailableMessage(), isError: true);
            return;
        }

        string normalizedPath;
        try
        {
            normalizedPath = NormalizeWorkspacePathForStart(_workspaceSelector.EditorPath);
        }
        catch (Exception ex)
        {
            SetWorkspaceMenuStatus($"{ex.Message} Choose a valid folder from the workspace menu before sending.", isError: true);
            return;
        }

        if (string.Equals(Path.GetFullPath(WorkspacePath), normalizedPath, StringComparison.Ordinal))
        {
            WorkspacePath = normalizedPath;
            _workspaceEditorOpen = false;
            SetWorkspaceMenuStatus("Workspace unchanged.");
            ApplyPropertyState();
            return;
        }

        _workspaceOperationInProgress = true;
        var draft = GetDraftText();
        try
        {
            CancelAutomaticStartup();
            await ResetAsync().ConfigureAwait(false);
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                WorkspacePath = normalizedPath;
                if (RuntimeConfiguration is not null)
                {
                    RuntimeConfiguration = RuntimeConfiguration with
                    {
                        WorkspacePath = normalizedPath,
                        ExistingSessionId = null,
                    };
                }

                SetDraftText(draft);
                _workspaceEditorOpen = false;
                SetWorkspaceMenuStatus("Workspace switched. Starting OpenCode...");
                _workspaceOperationInProgress = false;
                ApplyPropertyState();
                ScheduleAutomaticStartup();
            });
        }
        catch
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                _workspaceOperationInProgress = false;
                SetDraftText(draft);
                ApplyPropertyState();
            });
            throw;
        }
    }
}
