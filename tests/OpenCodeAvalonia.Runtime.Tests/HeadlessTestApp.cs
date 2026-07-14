using Avalonia;
using Avalonia.Headless;
using Avalonia.Themes.Fluent;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class HeadlessTestApp : Application
{
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
    }

    public static AppBuilder BuildAvaloniaApp()
    {
        return AppBuilder.Configure<HeadlessTestApp>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions());
    }
}
