using System.Reflection;
using Avalonia.Threading;
using OpenCodeAvalonia.Controls;

namespace OpenCodeAvalonia.Runtime.Tests;

internal static class NativePresentationTestHelpers
{
    internal static async Task DrainPreparedTranscriptAsync(OpenCodeControl control, CancellationToken cancellationToken = default)
    {
        // Admit the control's queued foreground/background sync before capturing
        // its owned work. Public DrainPresentationAsync retires selected history;
        // it is not a render-readiness API and can itself publish history changes.
        await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.SystemIdle, cancellationToken);
        var viewModel = control.DataContext!;
        var drain = (Task)viewModel.GetType().GetMethod("DrainRenderOperationsAsync", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(viewModel, null)!;
        await drain.WaitAsync(cancellationToken);
        await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background, cancellationToken);
    }
}
