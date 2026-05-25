using Avalonia;

namespace OpenCodeAvalonia.ZellijSampleHost;

internal static class Program
{
    public static ZellijSampleHostSettings StartupSettings { get; private set; } = new(Directory.GetCurrentDirectory(), ShellStateEnabled: false);

    [STAThread]
    public static void Main(string[] args)
    {
        try
        {
            StartupSettings = ZellijSampleHostSettings.FromArgs(args);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            StartupSettings = ZellijSampleHostSettings.CreateStartupError(Directory.GetCurrentDirectory(), ex.Message);
        }

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp()
    {
        return AppBuilder.Configure<App>()
            .UsePlatformDetect();
    }
}
