using Avalonia;
using Avalonia.Headless;
using Avalonia.Themes.Fluent;

namespace OpenCodeAvalonia.DebugHost.Tests;

public sealed class HeadlessDebugHostTestApp : Application
{
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
    }

    public static AppBuilder BuildAvaloniaApp()
    {
        return AppBuilder.Configure<HeadlessDebugHostTestApp>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions());
    }
}
