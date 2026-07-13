using Avalonia;

namespace OpenCodeAvalonia.ZellijSampleHost;

internal static class Program
{
    public static ZellijSampleHostSettings StartupSettings { get; private set; } = new(string.Empty, ShellStateEnabled: false);

    [STAThread]
    public static void Main(string[] args)
    {
        try
        {
            StartupSettings = ZellijSampleHostSettings.FromArgs(args);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            StartupSettings = ZellijSampleHostSettings.CreateStartupError(string.Empty, ex.Message);
        }

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp()
    {
        var builder = AppBuilder.Configure<App>()
            .UsePlatformDetect();
#if DEBUG
        builder = builder.WithDeveloperTools();
#endif
        return builder;
    }
}
