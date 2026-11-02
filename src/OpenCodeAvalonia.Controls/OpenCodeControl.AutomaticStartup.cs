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

    private static string? ValidateRuntimeConfigurationForStart(OpenCodeRuntimeConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        if (configuration.AcquisitionKind == OpenCodeRuntimeAcquisitionKind.ManagedWsl)
        {
            ValidateManagedWslRuntimeConfigurationForStart(configuration);
            return null;
        }

        return NormalizeWorkspacePathForStart(configuration.WorkspacePath);
    }

    private static void ValidateManagedWslRuntimeConfigurationForStart(OpenCodeRuntimeConfiguration configuration)
    {
        if (string.IsNullOrWhiteSpace(configuration.WorkspacePath))
        {
            throw new InvalidOperationException("Workspace path is required before starting OpenCode.");
        }

        if (configuration.ServerEndpoint is not null)
        {
            throw new InvalidOperationException("Managed WSL startup must not specify ServerEndpoint; runtime owns endpoint, auth, and process details.");
        }

        if (!string.IsNullOrWhiteSpace(configuration.ServerWorkspacePath))
        {
            throw new InvalidOperationException("Managed WSL startup must use ExecutionTarget.WorkspacePath instead of ServerWorkspacePath.");
        }

        var target = configuration.ExecutionTarget;
        if (target?.Kind != OpenCodeRuntimeTargetKind.WslDistro)
        {
            throw new InvalidOperationException("Managed WSL startup requires a WSL distro execution target.");
        }

        if (string.IsNullOrWhiteSpace(target.Authority))
        {
            throw new InvalidOperationException("Managed WSL startup requires a WSL distro/authority.");
        }

        if (!IsAbsoluteLinuxPath(target.WorkspacePath))
        {
            throw new InvalidOperationException("Managed WSL startup requires an absolute Linux workspace path.");
        }
    }

    private static bool IsAbsoluteLinuxPath(string? workspacePath)
    {
        return !string.IsNullOrWhiteSpace(workspacePath)
               && workspacePath.Trim().StartsWith("/", StringComparison.Ordinal);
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
                var normalizedPath = ValidateRuntimeConfigurationForStart(ResolveEffectiveRuntimeConfiguration());
                if (normalizedPath is not null
                    && RuntimeConfiguration is null
                    && !string.Equals(WorkspacePath, normalizedPath, StringComparison.Ordinal))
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
            var normalizedWorkspacePath = ValidateRuntimeConfigurationForStart(configuration);
            if (normalizedWorkspacePath is not null
                && RuntimeConfiguration is null
                && !string.Equals(WorkspacePath, normalizedWorkspacePath, StringComparison.Ordinal))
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
        var lifecycleVersion = Interlocked.Read(ref _lifecycleVersion);
        bool IsCurrent() => !cancellationToken.IsCancellationRequested && lifecycleVersion == Interlocked.Read(ref _lifecycleVersion);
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
                if (!IsCurrent()) return;
                _viewModel.SetControlStatus("Startup failed", ex.Message);
                ApplyPropertyState();
            }).ConfigureAwait(false);
            RaiseError(ex, IsCurrent);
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
