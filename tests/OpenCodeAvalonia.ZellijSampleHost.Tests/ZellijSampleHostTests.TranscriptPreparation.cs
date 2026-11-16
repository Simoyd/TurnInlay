using System.Reflection;
using Avalonia.Threading;
using OpenCodeAvalonia.Controls;

namespace OpenCodeAvalonia.ZellijSampleHost.Tests;

public sealed partial class ZellijSampleHostTests
{
    private static async Task WaitForPreparedTranscriptAsync(OpenCodeControl control)
    {
        await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.SystemIdle);
        var viewModel = control.DataContext!;
        await (Task)viewModel.GetType().GetMethod("DrainRenderOperationsAsync", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(viewModel, null)!;
        await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Render);
        await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background);
    }
}
