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
        return AppBuilder.Configure<App>()
            .UsePlatformDetect();
    }
}
