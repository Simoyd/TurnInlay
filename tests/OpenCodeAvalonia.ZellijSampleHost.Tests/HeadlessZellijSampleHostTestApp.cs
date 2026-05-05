using Avalonia;
using Avalonia.Headless;
using Avalonia.Themes.Fluent;

namespace OpenCodeAvalonia.ZellijSampleHost.Tests;

public sealed class HeadlessZellijSampleHostTestApp : Application
{
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
    }

    public static AppBuilder BuildAvaloniaApp()
    {
        return AppBuilder.Configure<HeadlessZellijSampleHostTestApp>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions());
    }
}
