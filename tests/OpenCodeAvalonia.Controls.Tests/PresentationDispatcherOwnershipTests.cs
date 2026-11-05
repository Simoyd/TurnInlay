using System.Reflection;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Themes.Fluent;
using OpenCodeAvalonia.Testing;

namespace OpenCodeAvalonia.Controls.Tests;

public sealed class PresentationDispatcherOwnershipTests
{
    [Fact]
    public async Task RetiredControlPostCannotClaimTheNextApplicationsUiDispatcher()
    {
        var session = new SharedHeadlessTestSession(typeof(DispatcherBoundaryTestApp));
        await using var lifetime = new OpenCodeControlPresentationLifetime(null);
        OpenCodeControl? retired = null;
        var invoked = false;
        var keptUiOwnership = false;
        var post = typeof(OpenCodeControl).GetMethod("PostTranscriptPresentation", BindingFlags.Instance | BindingFlags.NonPublic)!;
        try
        {
            await session.Dispatch(() => retired = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged }, CancellationToken.None);
            // Headless resets the global dispatcher before the next platform initializer.
            // Force a late worker callback into that exact interval, without sleeps/retries.
            DispatcherBoundaryTestApp.BeforePlatformInitialization = () =>
            {
                Task.Run(() => post.Invoke(retired, [lifetime, (Action)(() => invoked = true)]))
                    .WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
                keptUiOwnership = Avalonia.Threading.Dispatcher.UIThread.CheckAccess();
                if (!keptUiOwnership)
                {
                    // Restore the unit-test boundary before compositor initialization so
                    // a failing assertion cannot strand Headless session disposal.
                    typeof(Avalonia.Threading.Dispatcher).GetMethod("ResetBeforeUnitTests", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)!
                        .Invoke(null, null);
                }
            };
            await session.Dispatch(() =>
            {
                Assert.True(Avalonia.Threading.Dispatcher.UIThread.CheckAccess());
                Assert.True(keptUiOwnership, "A retired control's worker post claimed the new global UI dispatcher.");
                Assert.False(invoked);
            }, CancellationToken.None);
            Assert.False(invoked);
        }
        finally
        {
            DispatcherBoundaryTestApp.BeforePlatformInitialization = null;
            // Headless completion may inline our continuation on its own loop thread.
            // Never synchronously join that thread from the continuation being joined.
            await Task.Run(session.Dispose).ConfigureAwait(false);
        }
    }
}

public sealed class DispatcherBoundaryTestApp : Application
{
    internal static Action? BeforePlatformInitialization { get; set; }
    public override void Initialize() => Styles.Add(new FluentTheme());
    public static AppBuilder BuildAvaloniaApp()
    {
        var builder = AppBuilder.Configure<DispatcherBoundaryTestApp>().UseHeadless(new AvaloniaHeadlessPlatformOptions());
        var initialize = builder.RuntimePlatformServicesInitializer;
        builder.UseRuntimePlatformSubsystem(() =>
        {
            BeforePlatformInitialization?.Invoke();
            initialize?.Invoke();
        }, "dispatcher-boundary-fixture");
        return builder;
    }
}
