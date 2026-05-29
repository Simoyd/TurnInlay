using Avalonia.Controls;
using Avalonia.Threading;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

public partial class OpenCodeControl
{
    private static string ResolveDefaultWorkspacePath()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrWhiteSpace(home) && Directory.Exists(home))
        {
            return home;
        }

        var currentDirectory = Environment.CurrentDirectory;
        return string.IsNullOrWhiteSpace(currentDirectory) ? "." : currentDirectory;
    }

    private OpenCodeRuntimeConfiguration ResolveEffectiveRuntimeConfiguration()
    {
        if (RuntimeConfiguration is { } explicitConfiguration)
        {
            return explicitConfiguration;
        }

        if (StartupMode == OpenCodeControlStartupMode.HostManaged)
        {
            throw new InvalidOperationException("RuntimeConfiguration is required for host-managed built-in startup.");
        }

        return new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = WorkspacePath,
            CreateSessionOnStart = false,
        };
    }

    private static string NormalizeWorkspacePathForStart(string workspacePath)
    {
        if (string.IsNullOrWhiteSpace(workspacePath))
        {
            throw new InvalidOperationException("Workspace path is required before starting OpenCode.");
        }

        var normalized = Path.GetFullPath(workspacePath.Trim());
        if (!Directory.Exists(normalized))
        {
            throw new InvalidOperationException($"Workspace path must be an existing directory: {normalized}");
        }

        return normalized;
    }

    private static void ValidateWorkspacePathForStart(string workspacePath)
    {
        _ = NormalizeWorkspacePathForStart(workspacePath);
    }

    private bool CanUseAutomaticStartup()
    {
        return StartupMode == OpenCodeControlStartupMode.Automatic
               && !Design.IsDesignMode
               && !_shutdownCts.IsCancellationRequested
               && Session is null;
    }

    private void ScheduleAutomaticStartup()
    {
        if (!CanUseAutomaticStartup() || !_isAttachedToVisualTree)
        {
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            if (!CanUseAutomaticStartup() || !_isAttachedToVisualTree)
            {
                return;
            }

            var task = GetOrCreateAutomaticStartupTask();
            _ = ObserveAutomaticStartupTaskAsync(task);
        }, DispatcherPriority.Loaded);
    }

    private async Task EnsureAutomaticStartupAsync(CancellationToken cancellationToken = default)
    {
        if (!CanUseAutomaticStartup())
        {
            return;
        }

        Task task;
        if (Dispatcher.UIThread.CheckAccess())
        {
            task = GetOrCreateAutomaticStartupTask();
        }
        else
        {
            task = await Dispatcher.UIThread.InvokeAsync<Task>(GetOrCreateAutomaticStartupTask);
        }
        await task.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task EnsureAutomaticWorkspacePathValidForSubmitAsync(CancellationToken cancellationToken = default)
    {
        if (!ShouldValidateAutomaticWorkspacePathForSubmit())
        {
            return;
        }

        Exception? validationError = null;
        await RunOnUiThreadAsync(() =>
        {
            if (!ShouldValidateAutomaticWorkspacePathForSubmit())
            {
                return;
            }

            try
            {
                var normalizedPath = NormalizeWorkspacePathForStart(ResolveEffectiveRuntimeConfiguration().WorkspacePath);
                if (RuntimeConfiguration is null && !string.Equals(WorkspacePath, normalizedPath, StringComparison.Ordinal))
                {
                    SetAndRaise(WorkspacePathProperty, ref _workspacePath, normalizedPath);
                }
            }
            catch (Exception ex)
            {
                var message = $"{ex.Message} Choose a valid folder from the workspace menu before sending.";
                SetWorkspaceMenuStatus(message, isError: true);
                ApplyPropertyState();
                validationError = new InvalidOperationException(message, ex);
            }
        }).WaitAsync(cancellationToken).ConfigureAwait(false);

        if (validationError is not null)
        {
            throw validationError;
        }
    }

    private bool ShouldValidateAutomaticWorkspacePathForSubmit()
    {
        return StartupMode == OpenCodeControlStartupMode.Automatic
               && Session is null
               && _ownsSession
               && !HasRecordedUserMessage;
    }

    private Task GetOrCreateAutomaticStartupTask()
    {
        if (!CanUseAutomaticStartup() || _activeSession is not null)
        {
            return Task.CompletedTask;
        }

        if (_automaticStartupTask is not null)
        {
            return _automaticStartupTask;
        }

        try
        {
            var configuration = ResolveEffectiveRuntimeConfiguration();
            var normalizedWorkspacePath = NormalizeWorkspacePathForStart(configuration.WorkspacePath);
            if (RuntimeConfiguration is null && !string.Equals(WorkspacePath, normalizedWorkspacePath, StringComparison.Ordinal))
            {
                SetAndRaise(WorkspacePathProperty, ref _workspacePath, normalizedWorkspacePath);
            }

            _viewModel.SetControlStatus("Starting OpenCode", null);
            _viewModel.SetStartupInProgress(true);
            ApplyPropertyState();
        }
        catch (Exception ex)
        {
            _viewModel.SetControlStatus("Startup failed", ex.Message);
            ApplyPropertyState();
            RaiseError(ex);
            _automaticStartupTask = Task.FromException(ex);
            return _automaticStartupTask;
        }

        _automaticStartupCts = CancellationTokenSource.CreateLinkedTokenSource(_shutdownCts.Token);
        _automaticStartupTask = RunAutomaticStartupAsync(_automaticStartupCts.Token);
        return _automaticStartupTask;
    }

    private async Task RunAutomaticStartupAsync(CancellationToken cancellationToken)
    {
        try
        {
            await StartAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (_shutdownCts.IsCancellationRequested || cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            await RunOnUiThreadAsync(() =>
            {
                _viewModel.SetControlStatus("Startup failed", ex.Message);
                ApplyPropertyState();
            }).ConfigureAwait(false);
            RaiseError(ex);
            throw;
        }
    }

    private static async Task ObserveAutomaticStartupTaskAsync(Task task)
    {
        try
        {
            await task.ConfigureAwait(false);
        }
        catch
        {
        }
    }

    private void CancelAutomaticStartup()
    {
        _automaticStartupCts?.Cancel();
        _automaticStartupCts?.Dispose();
        _automaticStartupCts = null;
        _automaticStartupTask = null;
    }
}
