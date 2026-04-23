using Avalonia;
using Avalonia.Headless;
using Avalonia.Themes.Fluent;

namespace OpenCodeAvalonia.SampleHost.Tests;

public sealed class HeadlessSampleHostTestApp : Application
{
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
    }

    public static AppBuilder BuildAvaloniaApp()
    {
        return AppBuilder.Configure<HeadlessSampleHostTestApp>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions());
    }
}
