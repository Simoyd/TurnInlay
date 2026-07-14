using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless;
using Avalonia.Skia;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using OpenCodeAvalonia.Controls;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.LiveSmoke;

internal sealed class LiveSmokeApp : Application
{
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
    }

    public static AppBuilder BuildAvaloniaApp()
    {
        return AppBuilder.Configure<LiveSmokeApp>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
    }
}

internal sealed record LiveSmokeRenderProof(
    double ControlWidth,
    double ControlHeight,
    int PixelWidth,
    int PixelHeight,
    bool ResponseVisible,
    string ScreenshotFileName);

internal sealed class LiveSmokeUiHost
{
    private readonly Window _window;
    private readonly OpenCodeControl _control;

    internal LiveSmokeUiHost(Window window, OpenCodeControl control)
    {
        _window = window;
        _control = control;
    }

    internal void Attach(IOpenCodeSession session)
    {
        _control.Session = session;
    }

    internal Task ResetAsync(CancellationToken cancellationToken)
    {
        return _control.ResetAsync(cancellationToken);
    }

    internal async Task<LiveSmokeRenderProof> CaptureAsync(
        string screenshotPath,
        string responseText,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var responseVisible = false;
        var terminalVisualReady = false;
        for (var pass = 0; pass < 50; pass++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await PumpAsync(1);
            var visibleText = ReadVisibleText(_control).ToArray();
            responseVisible = visibleText.Any(text => LiveSmokeValidation.IsPongResponse(text)
                || (!string.IsNullOrWhiteSpace(responseText)
                    && text.Contains(responseText.Trim(), StringComparison.OrdinalIgnoreCase)));
            var startupOverlayVisible = visibleText.Any(text => text is "OpenCode not started" or "Starting OpenCode");
            var activeRunChromeVisible = LiveSmokeValidation.HasActiveRunStatus(visibleText);
            if (responseVisible && !startupOverlayVisible && !activeRunChromeVisible)
            {
                terminalVisualReady = true;
                break;
            }

            await Task.Delay(20, cancellationToken);
        }

        responseVisible &= terminalVisualReady;
        await PumpAsync(2);
        var bitmap = _window.CaptureRenderedFrame();
        if (bitmap is null)
        {
            await PumpAsync(5);
            bitmap = _window.CaptureRenderedFrame();
        }

        if (bitmap is null)
        {
            throw new InvalidOperationException("Avalonia.Headless did not expose a rendered frame after one retry.");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(screenshotPath)!);
        using (bitmap)
        {
            bitmap.Save(screenshotPath);
            return new LiveSmokeRenderProof(
                _control.Bounds.Width,
                _control.Bounds.Height,
                bitmap.PixelSize.Width,
                bitmap.PixelSize.Height,
                responseVisible,
                Path.GetFileName(screenshotPath));
        }
    }

    internal async Task CloseAsync()
    {
        await _control.ResetAsync();
        _window.Close();
    }

    private static IEnumerable<string> ReadVisibleText(Control root)
    {
        foreach (var block in root.GetVisualDescendants().OfType<TextBlock>().Where(IsEffectivelyVisible))
        {
            if (!string.IsNullOrWhiteSpace(block.Text))
            {
                yield return block.Text;
            }

            if (block.Inlines is null)
            {
                continue;
            }

            var inlineText = string.Concat(block.Inlines.OfType<Run>().Select(run => run.Text));
            if (!string.IsNullOrWhiteSpace(inlineText))
            {
                yield return inlineText;
            }
        }
    }

    private static bool IsEffectivelyVisible(Control control)
    {
        return control.IsVisible
            && control.Opacity > 0.01
            && control.GetVisualAncestors().OfType<Control>()
                .All(ancestor => ancestor.IsVisible && ancestor.Opacity > 0.01);
    }

    private static async Task PumpAsync(int passes)
    {
        for (var index = 0; index < passes; index++)
        {
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Render);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick(1);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
        }
    }
}
