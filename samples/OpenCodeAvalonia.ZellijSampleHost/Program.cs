using Avalonia;

namespace OpenCodeAvalonia.ZellijSampleHost;

internal static class Program
{
    public static ZellijSampleHostSettings StartupSettings { get; private set; } = ZellijSampleHostSettings.CreateDefault();

    [STAThread]
    public static void Main(string[] args)
    {
        StartupSettings = ZellijSampleHostSettings.FromArgs(args);
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp()
    {
        return AppBuilder.Configure<App>()
            .UsePlatformDetect();
    }
}
