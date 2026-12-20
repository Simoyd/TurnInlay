using Avalonia;
using Avalonia.Headless;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Themes.Fluent;

namespace TurnInlay.ZellijSampleHost.Tests;

public sealed class HeadlessZellijSampleHostTestApp : Application
{
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        Styles.Add(new StyleInclude(new Uri("avares://TurnInlay.ZellijSampleHost"))
        {
            Source = new Uri("avares://TurnInlay.ZellijSampleHost/ZellijSampleChrome.Styles.axaml"),
        });
    }

    public static AppBuilder BuildAvaloniaApp()
    {
        return AppBuilder.Configure<HeadlessZellijSampleHostTestApp>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions());
    }
}
