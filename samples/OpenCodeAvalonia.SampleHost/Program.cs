using Avalonia;

namespace OpenCodeAvalonia.SampleHost;

internal static class Program
{
    public static SampleHostSettings StartupSettings { get; private set; } = SampleHostSettings.CreateDefault();

    [STAThread]
    public static void Main(string[] args)
    {
        StartupSettings = SampleHostSettings.FromArgs(args);
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp()
    {
        return AppBuilder.Configure<App>()
            .UsePlatformDetect();
    }
}
