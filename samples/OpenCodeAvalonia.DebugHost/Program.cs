using Avalonia;

namespace OpenCodeAvalonia.DebugHost;

internal static class Program
{
    public static DebugHostSettings StartupSettings { get; private set; } = DebugHostSettings.CreateDefault();

    [STAThread]
    public static void Main(string[] args)
    {
        StartupSettings = DebugHostSettings.FromArgs(args);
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
