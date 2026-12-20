using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Skia;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using TurnInlay.Controls;
using TurnInlay.Core;

namespace TurnInlay.UiSnapshots;

internal static class Program
{
    private const string RunId = "run-local";
    private const double RenderScaling = 1;
    private static readonly SnapshotSize[] DefaultSizes = [new(900, 700)];
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public static async Task<int> Main(string[] args)
    {
        if (!SnapshotOptions.TryParse(args, out var options, out var parseError))
        {
            Console.Error.WriteLine(parseError);
            PrintUsage(Console.Error);
            return 2;
        }

        if (options.ShowHelp)
        {
            PrintUsage(Console.Out);
            return 0;
        }

        var catalog = SnapshotTargetCatalog.Create();
        if (options.List)
        {
            foreach (var target in catalog.OrderBy(target => target.Id, StringComparer.Ordinal))
            {
                var status = target.IsSupported ? "available" : "deferred";
                Console.WriteLine($"{target.Id}\t{status}\t{target.Description}");
            }

            return 0;
        }

        var selectedTargets = SelectTargets(catalog, options.OnlyTargetIds);
        if (selectedTargets.UnknownTargetIds.Count > 0)
        {
            Console.Error.WriteLine($"Unknown target id(s): {string.Join(", ", selectedTargets.UnknownTargetIds)}");
            return 2;
        }

        var sizes = options.Sizes.Count == 0 ? DefaultSizes : options.Sizes;
        var runDirectory = Path.Combine(options.OutputRoot, RunId);
        Directory.CreateDirectory(runDirectory);

        var entries = new List<SnapshotManifestEntry>();
        Console.Error.WriteLine("Starting Avalonia.Headless UI snapshot session.");
        using var session = HeadlessUnitTestSession.StartNew(typeof(SnapshotApp), AvaloniaTestIsolationLevel.PerTest);
        foreach (var target in selectedTargets.Targets.OrderBy(target => target.Id, StringComparer.Ordinal))
        {
            if (!target.IsSupported)
            {
                foreach (var size in sizes)
                {
                    entries.Add(SnapshotManifestEntry.Skipped(target, size, target.DeferredReason ?? "Target is deferred."));
                }

                continue;
            }

            foreach (var size in sizes)
            {
                Console.Error.WriteLine($"Capturing {target.Id} at {size}.");
                var entry = await session.Dispatch(
                    () => CaptureTargetAsync(target, size, runDirectory),
                    CancellationToken.None).ConfigureAwait(false);
                entries.Add(entry);
            }
        }

        var manifest = new SnapshotManifest(
            RunId,
            SnapshotEnvironment.Create(),
            entries.OrderBy(entry => entry.TargetId, StringComparer.Ordinal).ThenBy(entry => entry.RequestedDipSize, StringComparer.Ordinal).ToArray());
        var manifestPath = Path.Combine(runDirectory, "manifest.json");
        await File.WriteAllTextAsync(manifestPath, JsonSerializer.Serialize(manifest, JsonOptions)).ConfigureAwait(false);
        await File.WriteAllTextAsync(Path.Combine(runDirectory, "index.html"), GalleryWriter.Build(manifest)).ConfigureAwait(false);

        Console.WriteLine($"Wrote UI snapshots to {Path.Combine(options.OutputRoot, RunId)}");
        return entries.Any(entry => entry.Status == SnapshotStatus.Failed) ? 1 : 0;
    }

    private static SelectedTargets SelectTargets(IReadOnlyList<SnapshotTarget> catalog, IReadOnlyList<string> onlyTargetIds)
    {
        if (onlyTargetIds.Count == 0)
        {
            return new SelectedTargets(catalog, Array.Empty<string>());
        }

        var byId = catalog.ToDictionary(target => target.Id, StringComparer.OrdinalIgnoreCase);
        var targets = new List<SnapshotTarget>();
        var unknown = new List<string>();
        foreach (var targetId in onlyTargetIds)
        {
            if (byId.TryGetValue(targetId, out var target))
            {
                targets.Add(target);
            }
            else
            {
                unknown.Add(targetId);
            }
        }

        return new SelectedTargets(targets, unknown);
    }

    private static async Task<SnapshotManifestEntry> CaptureTargetAsync(SnapshotTarget target, SnapshotSize size, string runDirectory)
    {
        await using var scene = target.CreateScene();
        var window = new Window
        {
            Width = size.Width,
            Height = size.Height,
            Content = scene.Root,
            Background = Brushes.Transparent,
        };

        try
        {
            window.SetRenderScaling(RenderScaling);
            window.Show();
            await Task.Delay(75);
            await WaitForLayoutAsync(2);
            var proof = await scene.PrepareAsync(window);
            if (proof.IsFailed)
            {
                return SnapshotManifestEntry.Failed(target, size, proof, $"Scene preparation proof failed: {proof.Message}");
            }

            await PumpRenderedFrameAsync(2);
            var imageRelativePath = $"{target.Id}/{size}.png";
            var imagePath = Path.Combine(runDirectory, target.Id, $"{size}.png");
            var bitmap = window.CaptureRenderedFrame();
            if (bitmap is null)
            {
                await WaitForLayoutAsync(4);
                bitmap = window.CaptureRenderedFrame();
            }

            if (bitmap is null)
            {
                return SnapshotManifestEntry.Failed(target, size, proof, "Avalonia.Headless did not expose a rendered frame after one retry.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(imagePath)!);
            using (bitmap)
            {
                bitmap.Save(imagePath);
                return SnapshotManifestEntry.Captured(target, size, bitmap.PixelSize, imageRelativePath, proof);
            }
        }
        catch (Exception ex)
        {
            return SnapshotManifestEntry.Failed(target, size, PopupProof.NotApplicable, $"{ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            window.Close();
        }
    }

    internal static async Task WaitForLayoutAsync(int passes)
    {
        for (var index = 0; index < passes; index++)
        {
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Render);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
        }
    }

    internal static async Task PumpRenderedFrameAsync(int passes)
    {
        for (var index = 0; index < passes; index++)
        {
            AvaloniaHeadlessPlatform.ForceRenderTimerTick(1);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
        }
    }

    private static void PrintUsage(TextWriter writer)
    {
        writer.WriteLine("Usage: dotnet run --project tools/TurnInlay.UiSnapshots -- [--list] [--out .ui-snapshots] [--only id1,id2] [--sizes 900x700,360x700]");
    }

    private sealed record SelectedTargets(IReadOnlyList<SnapshotTarget> Targets, IReadOnlyList<string> UnknownTargetIds);
}

internal sealed class SnapshotApp : Application
{
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
    }

    public static AppBuilder BuildAvaloniaApp()
    {
        return AppBuilder.Configure<SnapshotApp>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
    }
}

internal sealed record SnapshotOptions(
    bool List,
    bool ShowHelp,
    string OutputRoot,
    IReadOnlyList<string> OnlyTargetIds,
    IReadOnlyList<SnapshotSize> Sizes)
{
    public static bool TryParse(string[] args, [NotNullWhen(true)] out SnapshotOptions? options, [NotNullWhen(false)] out string? error)
    {
        var list = false;
        var help = false;
        var outputRoot = ProgramDefaults.OutputRoot;
        var targetIds = new List<string>();
        var sizes = new List<SnapshotSize>();

        for (var index = 0; index < args.Length; index++)
        {
            var arg = args[index];
            switch (arg)
            {
                case "--list":
                    list = true;
                    break;
                case "--help" or "-h":
                    help = true;
                    break;
                case "--out":
                    if (!TryReadValue(args, ref index, out outputRoot))
                    {
                        return Fail(out options, out error, "--out requires a value.");
                    }
                    break;
                case "--only":
                    if (!TryReadValue(args, ref index, out var onlyValue))
                    {
                        return Fail(out options, out error, "--only requires a comma-separated target list.");
                    }

                    targetIds.AddRange(SplitCommaList(onlyValue));
                    break;
                case "--sizes":
                    if (!TryReadValue(args, ref index, out var sizesValue))
                    {
                        return Fail(out options, out error, "--sizes requires a comma-separated size list.");
                    }

                    foreach (var sizeText in SplitCommaList(sizesValue))
                    {
                        if (!SnapshotSize.TryParse(sizeText, out var size))
                        {
                            return Fail(out options, out error, $"Invalid size '{sizeText}'. Expected WIDTHxHEIGHT.");
                        }

                        sizes.Add(size);
                    }
                    break;
                default:
                    return Fail(out options, out error, $"Unknown argument '{arg}'.");
            }
        }

        if (string.IsNullOrWhiteSpace(outputRoot))
        {
            return Fail(out options, out error, "--out cannot be empty.");
        }

        options = new SnapshotOptions(list, help, outputRoot, targetIds.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(), sizes);
        error = null;
        return true;
    }

    private static bool TryReadValue(string[] args, ref int index, [NotNullWhen(true)] out string? value)
    {
        if (index + 1 >= args.Length || args[index + 1].StartsWith("--", StringComparison.Ordinal))
        {
            value = null;
            return false;
        }

        index++;
        value = args[index];
        return true;
    }

    private static IEnumerable<string> SplitCommaList(string value)
    {
        return value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    private static bool Fail(out SnapshotOptions? options, out string? error, string message)
    {
        options = null;
        error = message;
        return false;
    }
}

internal static class ProgramDefaults
{
    public const string OutputRoot = ".ui-snapshots";
}

internal readonly record struct SnapshotSize(int Width, int Height)
{
    public static bool TryParse(string text, out SnapshotSize size)
    {
        var parts = text.Split('x', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 2
            && int.TryParse(parts[0], out var width)
            && int.TryParse(parts[1], out var height)
            && width > 0
            && height > 0)
        {
            size = new SnapshotSize(width, height);
            return true;
        }

        size = default;
        return false;
    }

    public override string ToString()
    {
        return $"{Width}x{Height}";
    }
}

internal sealed record SnapshotTarget(
    string Id,
    string Description,
    bool IsSupported,
    Func<ISnapshotScene> CreateScene,
    bool RequiresPopupProof = false,
    string? DeferredReason = null);

internal static class SnapshotTargetCatalog
{
    public static IReadOnlyList<SnapshotTarget> Create()
    {
        return
        [
            new("control-agent-picker-open", "AgentSessionView with sanitized agent selector dropdown open.", true, () => ControlSnapshotScene.Create(ControlFixtureKind.AgentPickerOpen), RequiresPopupProof: true),
            new("control-constrained-width", "AgentSessionView at narrow widths with sanitized composer selectors visible.", true, () => ControlSnapshotScene.Create(ControlFixtureKind.ConstrainedWidth)),
            new("control-mixed-transcript", "AgentSessionView with sanitized mixed markdown/tool/transcript content.", true, () => ControlSnapshotScene.Create(ControlFixtureKind.MixedTranscript)),
            new("control-phase-one-light", "Typed notices and independent retained-copy card, light host theme.", true, () => ControlSnapshotScene.Create(ControlFixtureKind.PhaseOneLight)),
            new("control-phase-one-dark", "Typed notices and independent retained-copy card, dark host theme.", true, () => ControlSnapshotScene.Create(ControlFixtureKind.PhaseOneDark)),
            new("control-phase-one-selected-light", "Selected grouped notices with keyboard focus and retained-copy hover, light host.", true, () => ControlSnapshotScene.Create(ControlFixtureKind.PhaseOneSelectedLight)),
            new("control-phase-one-selected-dark", "Selected grouped notices with keyboard focus and retained-copy hover, dark host.", true, () => ControlSnapshotScene.Create(ControlFixtureKind.PhaseOneSelectedDark)),
            new("control-phase-one-feedback-light", "Child feedback editor focus and unavailable retained file, light host.", true, () => ControlSnapshotScene.Create(ControlFixtureKind.PhaseOneFeedbackLight)),
            new("control-phase-one-feedback-dark", "Child feedback editor focus and unavailable retained file, dark host.", true, () => ControlSnapshotScene.Create(ControlFixtureKind.PhaseOneFeedbackDark)),
            new("control-pending-reply-light", "Held approval response in the existing card, light host.", true, () => ControlSnapshotScene.Create(ControlFixtureKind.PendingReplyLight)),
            new("control-pending-reply-dark", "Held approval response in the existing card, dark host.", true, () => ControlSnapshotScene.Create(ControlFixtureKind.PendingReplyDark)),
            new("control-working-collapsed-light", "One Working region, latest answer and independent background work, light host.", true, () => ControlSnapshotScene.Create(ControlFixtureKind.WorkingCollapsedLight)),
            new("control-transcript-loading-light", "Real preparation commit held with pane-local loading and an enabled composer, light host.", true, () => ControlSnapshotScene.Create(ControlFixtureKind.TranscriptLoadingLight)),
            new("control-transcript-loading-dark", "Real preparation commit held with pane-local loading and an enabled composer, dark host.", true, () => ControlSnapshotScene.Create(ControlFixtureKind.TranscriptLoadingDark)),
            new("control-working-collapsed-dark", "One Working region, latest answer and independent background work, dark host.", true, () => ControlSnapshotScene.Create(ControlFixtureKind.WorkingCollapsedDark)),
            new("control-working-expanded-light", "Superseded answer and native notices inside the existing Working disclosure, light host.", true, () => ControlSnapshotScene.Create(ControlFixtureKind.WorkingExpandedLight)),
            new("control-working-expanded-dark", "Superseded answer and native notices inside the existing Working disclosure, dark host.", true, () => ControlSnapshotScene.Create(ControlFixtureKind.WorkingExpandedDark)),
            new("control-reasoning-lines", "AgentSessionView with sanitized collapsed, expanded, active, long, and title-free reasoning lines.", true, () => ControlSnapshotScene.Create(ControlFixtureKind.ReasoningLines)),
            new("control-retry-failure", "Separate retry attempt rails with preserved partial content and stopped failure.", true, () => ControlSnapshotScene.Create(ControlFixtureKind.RetryFailure)),
            new("control-retry-success", "Successful retry preserves the earlier failure without a stale pending notice.", true, () => ControlSnapshotScene.Create(ControlFixtureKind.RetrySuccess)),
            new("control-session-error-light", "Visible session fault and preserved draft without opening a menu, light theme.", true, () => ControlSnapshotScene.Create(ControlFixtureKind.SessionErrorLight)),
            new("control-session-error-dark", "Visible session fault and preserved draft without opening a menu, dark theme.", true, () => ControlSnapshotScene.Create(ControlFixtureKind.SessionErrorDark)),
            new("control-tool-projection", "AgentSessionView with sanitized known-tool grammar and exact foreground Task states.", true, () => ControlSnapshotScene.Create(ControlFixtureKind.ToolProjection)),
            new("control-background-active-light", "Active shell, child and image stack while parent Ready, light theme.", true, () => ControlSnapshotScene.Create(ControlFixtureKind.BackgroundActiveLight)),
            new("control-background-active-dark", "Active shell, child and image stack while parent Ready, dark theme.", true, () => ControlSnapshotScene.Create(ControlFixtureKind.BackgroundActiveDark)),
            new("control-background-results-light", "Queued and consumed collapsed background results, light theme.", true, () => ControlSnapshotScene.Create(ControlFixtureKind.BackgroundResultsLight)),
            new("control-background-results-dark", "Queued and consumed collapsed background results, dark theme.", true, () => ControlSnapshotScene.Create(ControlFixtureKind.BackgroundResultsDark)),
            new("control-background-expanded-light", "Expanded complete background result alongside collapsed notices, light theme.", true, () => ControlSnapshotScene.Create(ControlFixtureKind.BackgroundExpandedLight)),
            new("control-background-expanded-dark", "Expanded complete background result alongside collapsed notices, dark theme.", true, () => ControlSnapshotScene.Create(ControlFixtureKind.BackgroundExpandedDark)),
            new("control-normal-dropdown", "Standalone Fluent ComboBox dropdown reference to prove popup pixel capture.", true, () => NormalDropdownScene.Create(), RequiresPopupProof: true),
            new("control-run-target-flyout", "AgentSessionView run-target flyout open with sanitized provider/model labels.", true, () => ControlSnapshotScene.Create(ControlFixtureKind.RunTargetFlyout), RequiresPopupProof: true),
            new("control-run-target-model-dropdown-open", "AgentSessionView run-target flyout plus nested model dropdown open.", true, () => ControlSnapshotScene.Create(ControlFixtureKind.RunTargetModelDropdownOpen), RequiresPopupProof: true),
            new("control-selector-parity-agent-hover", "AgentSessionView closed composer selectors with the agent selector pointer-over state.", true, () => ControlSnapshotScene.Create(ControlFixtureKind.SelectorParityAgentHover)),
            new("control-selector-parity-normal", "AgentSessionView closed composer selectors with no pointer-over selector state.", true, () => ControlSnapshotScene.Create(ControlFixtureKind.SelectorParityNormal)),
            new("control-selector-parity-run-target-hover", "AgentSessionView closed composer selectors with the run-target selector pointer-over state.", true, () => ControlSnapshotScene.Create(ControlFixtureKind.SelectorParityRunTargetHover)),
            new("sample-zellij-shell", "Deferred: sidecar-free sample-shell capture would require broader sample seams in this first pass.", false, DeferredScene.Create, DeferredReason: "Deferred to avoid public product APIs, sample orchestration, or broad sample-host seams."),
        ];
    }
}

internal interface ISnapshotScene : IAsyncDisposable
{
    Control Root { get; }

    Task<PopupProof> PrepareAsync(Window window);
}

internal enum ControlFixtureKind
{
    AgentPickerOpen,
    RunTargetFlyout,
    RunTargetModelDropdownOpen,
    SelectorParityNormal,
    SelectorParityAgentHover,
    SelectorParityRunTargetHover,
    ConstrainedWidth,
    MixedTranscript,
    ReasoningLines,
    ToolProjection,
    RetryFailure,
    RetrySuccess,
    SessionErrorLight,
    SessionErrorDark,
    PhaseOneLight,
    PhaseOneDark,
    PhaseOneSelectedLight,
    PhaseOneSelectedDark,
    PhaseOneFeedbackLight,
    PhaseOneFeedbackDark,
    PendingReplyLight,
    PendingReplyDark,
    TranscriptLoadingLight,
    TranscriptLoadingDark,
    WorkingCollapsedLight,
    WorkingCollapsedDark,
    WorkingExpandedLight,
    WorkingExpandedDark,
    BackgroundActiveLight,
    BackgroundActiveDark,
    BackgroundResultsLight,
    BackgroundResultsDark,
    BackgroundExpandedLight,
    BackgroundExpandedDark,
}

internal sealed class ControlSnapshotScene : ISnapshotScene
{
    private readonly SnapshotFakeSession _session;
    private readonly ControlFixtureKind _kind;
    private readonly AgentSessionView _control;
    private readonly TaskCompletionSource _commitEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _releaseCommit = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Delegate? _originalCommit;

    private ControlSnapshotScene(SnapshotFakeSession session, ControlFixtureKind kind)
    {
        _session = session;
        _kind = kind;
        _control = new AgentSessionView
        {
            HeaderTitle = "Vision Fixture",
            Session = session,
        };
        if (kind is ControlFixtureKind.TranscriptLoadingLight or ControlFixtureKind.TranscriptLoadingDark)
        {
            // The existing internal presenter boundary is held only by this
            // synthetic scene; product readiness is not set or simulated here.
            var vm = _control.DataContext!;
            var property = vm.GetType().GetProperty("CommitTranscriptPresentationAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
            _originalCommit = (Delegate)property.GetValue(vm)!;
            var parameters = property.PropertyType.GenericTypeArguments.Take(4)
                .Select((type, index) => System.Linq.Expressions.Expression.Parameter(type, "p" + index)).ToArray();
            var call = System.Linq.Expressions.Expression.Call(System.Linq.Expressions.Expression.Constant(this),
                typeof(ControlSnapshotScene).GetMethod(nameof(HoldCommitAsync), BindingFlags.Instance | BindingFlags.NonPublic)!,
                System.Linq.Expressions.Expression.Convert(parameters[0], typeof(object)),
                System.Linq.Expressions.Expression.Convert(parameters[1], typeof(object)), parameters[2], parameters[3]);
            property.SetValue(vm, System.Linq.Expressions.Expression.Lambda(property.PropertyType, call, parameters).Compile());
        }
    }

    public Control Root => _control;

    public static ControlSnapshotScene Create(ControlFixtureKind kind)
    {
        var fixture = kind is ControlFixtureKind.TranscriptLoadingLight or ControlFixtureKind.TranscriptLoadingDark
            ? ControlFixtureKind.WorkingCollapsedLight : kind;
        return new ControlSnapshotScene(SnapshotFakeSession.Create(fixture), kind);
    }

    private async Task HoldCommitAsync(object lifetime, object scope, Action expose, CancellationToken cancellationToken)
    {
        _commitEntered.TrySetResult();
        await _releaseCommit.Task.WaitAsync(cancellationToken);
        await (Task)_originalCommit!.DynamicInvoke(lifetime, scope, expose, cancellationToken)!;
    }

    private async Task WaitForPreparedTranscriptAsync()
    {
        await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.SystemIdle);
        var vm = _control.DataContext!;
        await (Task)vm.GetType().GetMethod("DrainRenderOperationsAsync", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(vm, null)!;
        await Program.PumpRenderedFrameAsync(2);
    }

    public async Task<PopupProof> PrepareAsync(Window window)
    {
        if (_kind is ControlFixtureKind.TranscriptLoadingLight or ControlFixtureKind.TranscriptLoadingDark)
        {
            window.RequestedThemeVariant = _kind == ControlFixtureKind.TranscriptLoadingDark
                ? Avalonia.Styling.ThemeVariant.Dark : Avalonia.Styling.ThemeVariant.Light;
            await _commitEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await Program.PumpRenderedFrameAsync(2);
            if (!_control.FindControl<TextBlock>("TranscriptPreparationStatus")!.IsEffectivelyVisible
                || !_control.FindControl<TextBox>("ComposerTextBox")!.IsEffectivelyEnabled)
                return PopupProof.Failed("The held preparation did not preserve local loading and composer availability.");
            return PopupProof.NotApplicable;
        }
        await WaitForPreparedTranscriptAsync();
        if (_kind is ControlFixtureKind.WorkingCollapsedLight or ControlFixtureKind.WorkingCollapsedDark
            or ControlFixtureKind.WorkingExpandedLight or ControlFixtureKind.WorkingExpandedDark)
        {
            window.RequestedThemeVariant = _kind is ControlFixtureKind.WorkingCollapsedDark or ControlFixtureKind.WorkingExpandedDark
                ? Avalonia.Styling.ThemeVariant.Dark : Avalonia.Styling.ThemeVariant.Light;
            var working = _control.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "WorkingDetailToggleButton" && button.IsEffectivelyVisible);
            if (_kind is ControlFixtureKind.WorkingExpandedLight or ControlFixtureKind.WorkingExpandedDark)
            {
                working.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                working.Focus(NavigationMethod.Tab);
                await WaitForPreparedTranscriptAsync();
            }
            _control.FindControl<ScrollViewer>("TranscriptScrollViewer")!.Offset = default;
            return PopupProof.NotApplicable;
        }
        if (_kind is ControlFixtureKind.PendingReplyLight or ControlFixtureKind.PendingReplyDark)
        {
            window.RequestedThemeVariant = _kind == ControlFixtureKind.PendingReplyDark ? Avalonia.Styling.ThemeVariant.Dark : Avalonia.Styling.ThemeVariant.Light;
            var allow = _control.FindControl<Button>("ApprovalOnceButton")!;
            allow.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Program.PumpRenderedFrameAsync(2);
            if (allow.IsEffectivelyEnabled || !_control.GetVisualDescendants().OfType<TextBlock>().Any(text => text.Text == "Sending approval response..."))
                throw new InvalidOperationException("The held reply did not render pending feedback.");
            return PopupProof.NotApplicable;
        }
        if (_kind is ControlFixtureKind.PhaseOneSelectedLight or ControlFixtureKind.PhaseOneSelectedDark)
        {
            window.RequestedThemeVariant = _kind == ControlFixtureKind.PhaseOneSelectedDark ? Avalonia.Styling.ThemeVariant.Dark : Avalonia.Styling.ThemeVariant.Light;
            var compact = _control.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "CompactionSummaryToggleButton" && b.IsEffectivelyVisible);
            compact.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForPreparedTranscriptAsync();
            var group = _control.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "WorkingDetailToggleButton" && b.IsEffectivelyVisible);
            group.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForPreparedTranscriptAsync();
            var notice = _control.GetVisualDescendants().OfType<Button>().First(b => b.Name == "GeneratedContextToggleButton" && b.IsEffectivelyVisible);
            notice.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            notice.Focus(NavigationMethod.Tab);
            await Program.PumpRenderedFrameAsync(2);
            var file = _control.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "FilePartBlock" && b.IsEffectivelyVisible);
            window.MouseMove(file.TranslatePoint(new Point(8, 8), window)!.Value);
            return PopupProof.NotApplicable;
        }
        if (_kind is ControlFixtureKind.PhaseOneFeedbackLight or ControlFixtureKind.PhaseOneFeedbackDark)
        {
            window.RequestedThemeVariant = _kind == ControlFixtureKind.PhaseOneFeedbackDark ? Avalonia.Styling.ThemeVariant.Dark : Avalonia.Styling.ThemeVariant.Light;
            _control.FindControl<Button>("ApprovalRejectButton")!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Program.PumpRenderedFrameAsync(2);
            var editor = _control.FindControl<TextBox>("ApprovalFeedbackEditor")!;
            editor.Text = "Please limit the change to the requested file.";
            editor.Focus(NavigationMethod.Tab);
            var cancel = _control.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && Equals(b.Content, "Cancel"));
            window.MouseMove(cancel.TranslatePoint(new Point(8, 8), window)!.Value);
            return PopupProof.NotApplicable;
        }
        if (_kind is ControlFixtureKind.PhaseOneLight or ControlFixtureKind.PhaseOneDark)
        {
            window.RequestedThemeVariant = _kind == ControlFixtureKind.PhaseOneDark
                ? Avalonia.Styling.ThemeVariant.Dark : Avalonia.Styling.ThemeVariant.Light;
            var toggle = _control.GetVisualDescendants().OfType<Button>().First(b => b.Name == "GeneratedContextToggleButton" && b.IsEffectivelyVisible);
            toggle.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            toggle.Focus();
            await Program.PumpRenderedFrameAsync(2);
            return PopupProof.NotApplicable;
        }
        if (_kind is ControlFixtureKind.SessionErrorLight or ControlFixtureKind.SessionErrorDark)
            window.RequestedThemeVariant = _kind == ControlFixtureKind.SessionErrorDark ? Avalonia.Styling.ThemeVariant.Dark : Avalonia.Styling.ThemeVariant.Light;
        if (_kind is >= ControlFixtureKind.BackgroundActiveLight)
        {
            window.RequestedThemeVariant = _kind is ControlFixtureKind.BackgroundActiveDark or ControlFixtureKind.BackgroundResultsDark or ControlFixtureKind.BackgroundExpandedDark
                ? Avalonia.Styling.ThemeVariant.Dark : Avalonia.Styling.ThemeVariant.Light;
            if (_kind is ControlFixtureKind.BackgroundExpandedLight or ControlFixtureKind.BackgroundExpandedDark)
            {
                var toggle = _control.GetVisualDescendants().OfType<Button>().First(b => b.Name == "GeneratedContextToggleButton" && b.IsEffectivelyVisible);
                toggle.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            }
            await Program.PumpRenderedFrameAsync(2);
            return PopupProof.NotApplicable;
        }
        switch (_kind)
        {
            case ControlFixtureKind.AgentPickerOpen:
                return await OpenAgentPickerAsync();
            case ControlFixtureKind.RunTargetFlyout:
                return await OpenRunTargetFlyoutAsync(openModelDropdown: false);
            case ControlFixtureKind.RunTargetModelDropdownOpen:
                return await OpenRunTargetFlyoutAsync(openModelDropdown: true);
            case ControlFixtureKind.SelectorParityNormal:
                return await PrepareSelectorParityAsync(window, hoverAgentPicker: false, hoverRunTarget: false);
            case ControlFixtureKind.SelectorParityAgentHover:
                return await PrepareSelectorParityAsync(window, hoverAgentPicker: true, hoverRunTarget: false);
            case ControlFixtureKind.SelectorParityRunTargetHover:
                return await PrepareSelectorParityAsync(window, hoverAgentPicker: false, hoverRunTarget: true);
            case ControlFixtureKind.ConstrainedWidth:
                _control.SetDraftText("Inspect the fixture-only renderer notes.");
                return PopupProof.NotApplicable;
            case ControlFixtureKind.SessionErrorLight:
            case ControlFixtureKind.SessionErrorDark:
                _control.SetDraftText("Keep this unsent fixture draft.");
                return _control.FindControl<Border>("SessionErrorCard")?.IsVisible == true
                    ? PopupProof.NotApplicable : PopupProof.Failed("The session fault must be visible without opening a menu.");
            case ControlFixtureKind.MixedTranscript:
                return PopupProof.NotApplicable;
            case ControlFixtureKind.ReasoningLines:
                return await ExpandReasoningLineAsync();
            case ControlFixtureKind.ToolProjection:
                return await PrepareToolProjectionAsync();
            default:
                return PopupProof.NotApplicable;
        }
    }

    private async Task<PopupProof> ExpandReasoningLineAsync()
    {
        var button = _control.GetVisualDescendants()
            .OfType<Button>()
            .FirstOrDefault(candidate => candidate.Name == "ReasoningDetailToggleButton"
                && candidate.CommandParameter is { } detail
                && detail.GetType().GetProperty("HeaderText")?.GetValue(detail) is string header
                && string.Equals(header, "Thought: 13.7s", StringComparison.Ordinal));
        if (button is null)
        {
            return PopupProof.Failed("Expanded reasoning fixture toggle was not found.");
        }

        button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        await Program.PumpRenderedFrameAsync(2);
        return PopupProof.Open("Expanded reasoning fixture opened through the existing disclosure click path.");
    }

    private async Task<PopupProof> PrepareToolProjectionAsync()
    {
        var toolButtons = _control.GetVisualDescendants()
            .OfType<Button>()
            .Where(candidate => candidate.Name == "ToolDetailToggleButton")
            .ToArray();
        var expectedStatuses = new[] { " — Pending", " — Running", " — Completed", " — Error" };
        var observedStatuses = toolButtons
            .Select(button => button.CommandParameter?.GetType().GetProperty("StatusText")?.GetValue(button.CommandParameter) as string)
            .Where(static status => status is not null)
            .ToHashSet(StringComparer.Ordinal);
        if (toolButtons.Length < 16 || expectedStatuses.Any(status => !observedStatuses.Contains(status)))
        {
            return PopupProof.Failed($"Expected at least 16 realized tool rows and all normalized statuses; saw {toolButtons.Length} rows and {string.Join(",", observedStatuses)}.");
        }

        var rowGrids = toolButtons.Select(static button => button.Content as Grid).ToArray();
        if (rowGrids.Any(static grid => grid is null
                || grid.ColumnDefinitions.Count != 2
                || !grid.ColumnDefinitions[0].Width.IsAuto
                || !grid.ColumnDefinitions[1].Width.IsStar))
        {
            return PopupProof.Failed("Every tool row must use the shared marker/content template.");
        }

        var headers = rowGrids
            .Select(static grid => grid!.Children.OfType<DockPanel>().SingleOrDefault(panel => Grid.GetRow(panel) == 0))
            .ToArray();
        if (headers.Any(static header => header is null))
        {
            return PopupProof.Failed("Every tool row must realize one shared adaptive header.");
        }

        var genericButtons = toolButtons
            .Where(static button => button.CommandParameter?.GetType().GetProperty("ShowsTaskStatusIndicator")?.GetValue(button.CommandParameter) as bool? != true)
            .ToArray();
        var indicatorButtons = toolButtons
            .Where(static button => button.CommandParameter?.GetType().GetProperty("ShowsTaskStatusIndicator")?.GetValue(button.CommandParameter) as bool? == true)
            .ToArray();
        var genericStatusBlocks = genericButtons
            .Select(static button => ((Grid)button.Content!).Children.OfType<DockPanel>().Single(panel => Grid.GetRow(panel) == 0))
            .SelectMany(static header => header.Children.OfType<TextBlock>())
            .Where(static block => !block.Classes.Contains("toolHeaderText"))
            .ToArray();
        var renderedStatuses = genericStatusBlocks
            .Select(static block => string.Concat(block.TextLayout.TextLines.SelectMany(static line => line.TextRuns).Select(static run => run.Text.ToString())))
            .ToArray();
        if (expectedStatuses.Any(expected => !renderedStatuses.Contains(expected, StringComparer.Ordinal))
            || genericStatusBlocks.Any(static block => !block.IsVisible
                || block.TextTrimming != TextTrimming.None
                || block.TextLayout.TextLines.Count != 1
                || block.TextLayout.TextLines[0].HasCollapsed))
        {
            return PopupProof.Failed($"Generic status owners did not render every complete literal status: {string.Join(",", renderedStatuses)}.");
        }

        if (_control.Bounds.Width <= 400
            && !indicatorButtons
                .Select(static button => ((Grid)button.Content!).Children.OfType<DockPanel>().Single(panel => Grid.GetRow(panel) == 0))
                .SelectMany(static header => header.Children.OfType<TextBlock>())
                .Where(static block => block.Classes.Contains("toolHeaderText"))
                .Any(static block => block.TextLayout.TextLines.Count == 1 && block.TextLayout.TextLines[0].HasCollapsed))
        {
            return PopupProof.Failed("Narrow tool projection must trim a specialized Task title while preserving its leading state owner.");
        }

        var expectedTaskIndicators = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [" — Pending"] = "~",
            [" — Running"] = string.Empty,
            [" — Completed"] = "✓",
            [" — Error"] = "✕",
        };
        foreach (var button in indicatorButtons)
        {
            var tool = button.CommandParameter!;
            var status = tool.GetType().GetProperty("StatusText")?.GetValue(tool)?.ToString();
            var header = ((Grid)button.Content!).Children.OfType<DockPanel>().Single(panel => Grid.GetRow(panel) == 0);
            var literalStatus = header.Children.OfType<TextBlock>().Single(block => !block.Classes.Contains("toolHeaderText"));
            var indicator = header.Children.OfType<Grid>().Single();
            var running = indicator.Children.OfType<Grid>().Single();
            var glyph = indicator.Children.OfType<TextBlock>().Single();
            if (status is null
                || !expectedTaskIndicators.TryGetValue(status, out var expectedGlyph)
                || literalStatus.IsVisible
                || !indicator.IsVisible
                || running.IsVisible != string.Equals(status, " — Running", StringComparison.Ordinal)
                || running.Classes.Contains("taskRunningIndicator") != string.Equals(status, " — Running", StringComparison.Ordinal)
                || glyph.IsVisible != !string.Equals(status, " — Running", StringComparison.Ordinal)
                || !string.Equals(glyph.Text, expectedGlyph, StringComparison.Ordinal))
            {
                return PopupProof.Failed($"Task indicator projection was incomplete for {status ?? "unknown"}.");
            }
        }

        var bodies = toolButtons
            .Select(button => button.CommandParameter?.GetType().GetProperty("BodyText")?.GetValue(button.CommandParameter) as string)
            .Where(static body => body is not null)
            .Cast<string>()
            .ToArray();
        if (!bodies.Contains("Read fixture/README.md [offset=4, limit=20]", StringComparer.Ordinal)
            || !bodies.Contains("Write fixture/generated-output.txt", StringComparer.Ordinal)
            || !bodies.Any(body => body.StartsWith("Edit fixture/", StringComparison.Ordinal)
                && body.Contains("…", StringComparison.Ordinal)
                && body.EndsWith("[replaceAll=false]", StringComparison.Ordinal)))
        {
            return PopupProof.Failed("Read/Edit/Write fixture paths and the bounded long-path marker were not present before capture.");
        }

        var toolsByCallId = toolButtons
            .Select(static button => button.CommandParameter)
            .Where(static tool => tool?.GetType().GetProperty("CallId")?.GetValue(tool) is string)
            .ToDictionary(
                static tool => (string)tool!.GetType().GetProperty("CallId")!.GetValue(tool)!,
                static tool => tool!,
                StringComparer.Ordinal);
        if (!HasActivitySummary(toolsByCallId, "task-active", $"↳ Glob: {SnapshotFakeSession.ToolProjectionActiveActivityTitle}")
            || !HasActivitySummary(toolsByCallId, "task-completed", "↳ 12 toolcalls · 1m 5s")
            || !HasNoActivitySummary(toolsByCallId, "task-resumed")
            || !toolsByCallId.TryGetValue("task-pending-placeholder", out var pendingPlaceholder)
            || pendingPlaceholder.GetType().GetProperty("IsPendingTaskPlaceholder")?.GetValue(pendingPlaceholder) as bool? != true
            || pendingPlaceholder.GetType().GetProperty("IsSpecializedTask")?.GetValue(pendingPlaceholder) as bool? == true
            || !string.Equals(pendingPlaceholder.GetType().GetProperty("BodyText")?.GetValue(pendingPlaceholder)?.ToString(), "Delegating…", StringComparison.Ordinal)
            || !string.Equals(pendingPlaceholder.GetType().GetProperty("ExpandedStatusText")?.GetValue(pendingPlaceholder)?.ToString(), "Pending", StringComparison.Ordinal)
            || !HasNoActivitySummary(toolsByCallId, "task-pending-placeholder")
            || !toolsByCallId.TryGetValue("task-generic", out var genericTask)
            || genericTask.GetType().GetProperty("IsSpecializedTask")?.GetValue(genericTask) as bool? == true)
        {
            return PopupProof.Failed("Task fixture semantics were invalid: active/completed summaries, resumed omission, safe Pending placeholder, and unqualified non-Pending generic fallback are required.");
        }

        var bash = toolButtons.FirstOrDefault(button =>
            button.CommandParameter?.GetType().GetProperty("BodyText")?.GetValue(button.CommandParameter) is string body
            && body.StartsWith("Bash —", StringComparison.Ordinal));
        if (bash is null)
        {
            return PopupProof.Failed("Bash fixture disclosure was not found.");
        }

        if (_control.Bounds.Width > 400)
        {
            bash.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Program.PumpRenderedFrameAsync(2);
            if (bash.CommandParameter?.GetType().GetProperty("IsExpanded")?.GetValue(bash.CommandParameter) is not true)
            {
                return PopupProof.Failed("Bash fixture did not expand through the existing disclosure path.");
            }
        }

        if (_control.FindControl<ScrollViewer>("TranscriptScrollViewer") is { } scroller)
        {
            scroller.Offset = new Vector(0, 0);
        }

        await Program.PumpRenderedFrameAsync(2);
        return PopupProof.Open(_control.Bounds.Width > 400
            ? "Sanitized generic rows retained all literal statuses; qualified Tasks and the safe unqualified Pending placeholder realized passive indicators without visible status suffixes; unqualified non-Pending Task stayed generic; Bash raw details expanded."
            : "Sanitized generic rows retained all literal statuses; qualified Tasks and the safe unqualified Pending placeholder realized passive indicators without visible status suffixes; unqualified non-Pending Task stayed generic; narrow titles trimmed without an extra status slot.");
    }

    private static bool HasActivitySummary(
        IReadOnlyDictionary<string, object> toolsByCallId,
        string callId,
        string expectedText)
    {
        if (!toolsByCallId.TryGetValue(callId, out var tool))
        {
            return false;
        }

        var hasSummary = tool.GetType().GetProperty("HasActivitySummary")?.GetValue(tool) as bool? == true;
        return hasSummary
            && string.Equals(
                tool.GetType().GetProperty("ActivitySummaryText")?.GetValue(tool)?.ToString(),
                expectedText,
                StringComparison.Ordinal);
    }

    private static bool HasNoActivitySummary(
        IReadOnlyDictionary<string, object> toolsByCallId,
        string callId)
    {
        return toolsByCallId.TryGetValue(callId, out var tool)
            && (tool.GetType().GetProperty("HasActivitySummary")?.GetValue(tool) as bool?) != true;
    }

    public async ValueTask DisposeAsync()
    {
        _releaseCommit.TrySetResult();
        _session.PendingReplyRelease?.TrySetResult();
        await _control.ResetAsync();
        await _session.DisposeAsync();
    }

    private async Task<PopupProof> OpenAgentPickerAsync()
    {
        var picker = GetControlField<ComboBox>("_agentPicker");
        if (picker is null)
        {
            return PopupProof.Failed("AgentPicker was not found.");
        }

        picker.IsDropDownOpen = true;
        await Program.PumpRenderedFrameAsync(2);
        return picker.IsDropDownOpen
            ? PopupProof.Open("AgentPicker.IsDropDownOpen=true; marker items VISION_AGENT_ALPHA/VISION_AGENT_BETA should be visible in the PNG.")
            : PopupProof.Failed("AgentPicker dropdown did not remain open.");
    }

    private async Task<PopupProof> PrepareSelectorParityAsync(Window window, bool hoverAgentPicker, bool hoverRunTarget)
    {
        var picker = GetControlField<ComboBox>("_agentPicker");
        var button = GetControlField<Button>("_runTargetButton");
        if (picker is null || button is null)
        {
            return PopupProof.Failed("AgentPicker or RunTargetButton was not found.");
        }

        if (hoverAgentPicker)
        {
            window.MouseMove(CenterOf(picker, window), RawInputModifiers.None);
        }
        else if (hoverRunTarget)
        {
            window.MouseMove(CenterOf(button, window), RawInputModifiers.None);
        }
        else
        {
            window.MouseMove(new Point(1, 1), RawInputModifiers.None);
        }

        await Program.PumpRenderedFrameAsync(2);
        return PopupProof.NotApplicable;
    }

    private async Task<PopupProof> OpenRunTargetFlyoutAsync(bool openModelDropdown)
    {
        var button = GetControlField<Button>("_runTargetButton");
        if (button is null)
        {
            return PopupProof.Failed("RunTargetButton was not found.");
        }

        FlyoutBase.ShowAttachedFlyout(button);
        await Program.PumpRenderedFrameAsync(2);
        var border = _control.FindControl<Border>("RunTargetFlyoutBorder");
        if (border is null || !border.IsVisible || border.Bounds.Width <= 0 || border.Bounds.Height <= 0)
        {
            return PopupProof.Failed("RunTargetFlyoutBorder was not visible after opening the flyout.");
        }

        if (!openModelDropdown)
        {
            return PopupProof.Open("RunTargetFlyoutBorder visible with positive bounds; marker provider/model labels should be visible in the PNG.");
        }

        var modelPicker = GetControlField<ComboBox>("_modelPicker");
        if (modelPicker is null)
        {
            return PopupProof.Failed("ModelPicker was not found inside the run-target flyout.");
        }

        modelPicker.IsDropDownOpen = true;
        await Program.PumpRenderedFrameAsync(2);
        return modelPicker.IsDropDownOpen
            ? PopupProof.Open("RunTargetFlyoutBorder visible and ModelPicker.IsDropDownOpen=true; marker model labels should be visible in the PNG.")
            : PopupProof.Failed("ModelPicker dropdown did not remain open.");
    }

    private T? GetControlField<T>(string fieldName)
        where T : Control
    {
        var field = typeof(AgentSessionView).GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        return field?.GetValue(_control) as T;
    }

    private static Point CenterOf(Control child, Visual ancestor)
    {
        var point = child.TranslatePoint(new Point(0, 0), ancestor);
        return point is { } topLeft
            ? new Point(topLeft.X + child.Bounds.Width / 2, topLeft.Y + child.Bounds.Height / 2)
            : new Point(1, 1);
    }
}

internal sealed class NormalDropdownScene : ISnapshotScene
{
    private readonly ComboBox _comboBox = new()
    {
        Name = "NormalDropdown",
        Width = 280,
        ItemsSource = new[] { "VISION_NORMAL_ALPHA", "VISION_NORMAL_BETA", "VISION_NORMAL_GAMMA" },
        SelectedIndex = 0,
    };

    private NormalDropdownScene()
    {
        Root = new Border
        {
            Padding = new Thickness(28),
            Background = new SolidColorBrush(Color.Parse("#111821")),
            Child = new StackPanel
            {
                Spacing = 12,
                Children =
                {
                    new TextBlock
                    {
                        Text = "Normal dropdown popup proof",
                        FontSize = 20,
                        FontWeight = FontWeight.SemiBold,
                    },
                    new TextBlock
                    {
                        Text = "Synthetic marker labels only; no provider, account, path, or workspace data.",
                        Foreground = new SolidColorBrush(Color.Parse("#B7C3D6")),
                    },
                    _comboBox,
                },
            },
        };
    }

    public Control Root { get; }

    public static NormalDropdownScene Create()
    {
        return new NormalDropdownScene();
    }

    public async Task<PopupProof> PrepareAsync(Window window)
    {
        _comboBox.IsDropDownOpen = true;
        await Program.PumpRenderedFrameAsync(2);
        return _comboBox.IsDropDownOpen
            ? PopupProof.Open("Normal ComboBox.IsDropDownOpen=true; marker items VISION_NORMAL_ALPHA/BETA/GAMMA should be visible in the PNG.")
            : PopupProof.Failed("Normal ComboBox dropdown did not remain open.");
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }
}

internal sealed class DeferredScene : ISnapshotScene
{
    private DeferredScene()
    {
    }

    public Control Root { get; } = new Border();

    public static ISnapshotScene Create()
    {
        return new DeferredScene();
    }

    public Task<PopupProof> PrepareAsync(Window window)
    {
        return Task.FromResult(PopupProof.NotApplicable);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }
}

internal sealed class SnapshotFakeSession : ITurnInlaySession, ITurnInlayAgentSession, ITurnInlayTaskProgressSession, ITurnInlayChildTaskLifecycleSession, ITurnInlayChildTaskActivitySession, ITurnInlayBackgroundActivitySession, ITurnInlayTranscriptHistorySession
{
    public TurnInlayTranscriptInput CaptureTranscriptInput() => new(SessionId, Messages, State, Capabilities)
    {
        Baseline = TranscriptBaseline, SelectedRegion = SelectedCompactionRegion,
        RetiredOwnerIds = PhysicallyRetiredTranscriptOwnerIds, TodoItems = TodoItems,
        ChildTasks = ChildTaskLifecycles, ChildTaskActivity = ChildTaskActivitySummaries,
    };
    private static readonly DateTimeOffset FixtureTime = DateTimeOffset.UnixEpoch.AddDays(20_000);

    private SnapshotFakeSession()
    {
    }

    public string SessionId { get; private init; } = "vision-fixture-session";
    public string? ExecutionDirectory => null;

    public string? Title { get; private init; } = "Vision fixture session";

    public TurnInlaySessionState State { get; private init; } = TurnInlaySessionState.Ready;

    public string StatusText { get; private init; } = "Ready";

    public bool IsBusy => State != TurnInlaySessionState.Ready;

    public bool CanCancel { get; private init; }

    public string? LastError { get; private init; }

    public IReadOnlyList<TurnInlayMessage> Messages { get; private init; } = Array.Empty<TurnInlayMessage>();

    public IReadOnlyList<TurnInlayToolActivity> ToolActivities { get; private init; } = Array.Empty<TurnInlayToolActivity>();

    public IReadOnlyList<TurnInlayChildTaskLifecycle> ChildTaskLifecycles { get; private init; } = Array.Empty<TurnInlayChildTaskLifecycle>();

    public IReadOnlyList<TurnInlayBackgroundActivity> BackgroundActivities { get; private init; } = [];
    public Task<TurnInlayBackgroundShellOutputPage> ReadBackgroundShellOutputAsync(TurnInlayBackgroundActivity activity, long cursor, int limit, CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException("Static fixture does not read live shell output.");

    public IReadOnlyDictionary<TurnInlaySessionBoundTaskKey, TurnInlayTaskActivitySummary> ChildTaskActivitySummaries { get; private init; } = new Dictionary<TurnInlaySessionBoundTaskKey, TurnInlayTaskActivitySummary>();

    public TurnInlayApprovalRequest? PendingApproval { get; private set; }
    internal TaskCompletionSource? PendingReplyRelease { get; private init; }

    private TurnInlayCompactionRegionDescriptor? _selectedFixtureRegion;
    private IReadOnlyList<TurnInlayMessage> _selectedFixtureMessages = [];
    public TurnInlayTranscriptBaseline TranscriptBaseline => new(_selectedFixtureRegion is null ? [] : [_selectedFixtureRegion])
    { CurrentRows = Rows(Messages) };
    public TurnInlayCompactionRegionBody SelectedCompactionRegion { get; private set; } = TurnInlayCompactionRegionBody.Empty;
    public IReadOnlySet<string> PhysicallyRetiredTranscriptOwnerIds { get; } = new HashSet<string>();
    public void AttachTranscriptPresentation(object owner) { }
    public void DetachTranscriptPresentation(object owner) => SelectedCompactionRegion = TurnInlayCompactionRegionBody.Empty;
    public Task DrainPresentationAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task SelectCompactionRegionAsync(TurnInlayCompactionRegionDescriptor? descriptor, CancellationToken cancellationToken = default)
    {
        SelectedCompactionRegion = descriptor is null ? TurnInlayCompactionRegionBody.Empty : new(descriptor, TurnInlayCompactionRegionBodyStatus.Complete, _selectedFixtureMessages) { Rows = Rows(_selectedFixtureMessages) };
        Changed?.Invoke(this, new(TurnInlaySessionChangeKind.Transcript));
        return Task.CompletedTask;
    }
    private static IReadOnlyList<TurnInlayTranscriptSemanticRow> Rows(IReadOnlyList<TurnInlayMessage> messages) => messages.Select(m => new TurnInlayTranscriptSemanticRow(m.Id, m.Role == TurnInlayMessageRole.Assistant ? TurnInlayTranscriptSemanticRowKind.Final : TurnInlayTranscriptSemanticRowKind.Ordinary, m)).ToArray();

    public TurnInlayQuestionRequest? PendingQuestion => null;

    public TurnInlaySessionCapabilities Capabilities { get; private set; } = TurnInlaySessionCapabilities.Empty;

    public IReadOnlyList<TurnInlayTodoItem> TodoItems => Capabilities.TodoItems;

    public event EventHandler<TurnInlaySessionChangedEventArgs>? Changed;

    public static SnapshotFakeSession Create(ControlFixtureKind kind)
    {
        if (kind is ControlFixtureKind.WorkingCollapsedLight or ControlFixtureKind.WorkingCollapsedDark
            or ControlFixtureKind.WorkingExpandedLight or ControlFixtureKind.WorkingExpandedDark)
        {
            TurnInlayMessage Text(string id, TurnInlayMessageRole role, string text, TurnInlayMessageMetadata? metadata = null) =>
                new(id, role, FixtureTime, [new TurnInlayTextMessagePart(text)], metadata ?? new(null, null), [], TurnInlayMessageActionAvailability.Copy);
            return new SnapshotFakeSession
            {
                Messages = [
                    Text("request", TurnInlayMessageRole.User, "Review the sample change and its background checks."),
                    Text("work", TurnInlayMessageRole.Assistant, "Inspecting the sample implementation."),
                    Text("instructions", TurnInlayMessageRole.System, "Complete fixture instructions.",
                        new(null, null) { Notice = new(TurnInlayNativeNoticeKind.InstructionLoad, "Loaded fixture instructions") }),
                    Text("earlier-answer", TurnInlayMessageRole.Assistant, "Initial review complete; background checks are still running."),
                    Text("result", TurnInlayMessageRole.System, "Complete fixture result: the sample checks passed.",
                        new(null, null) { BackgroundResult = new(TurnInlayBackgroundActivityKind.Shell, "Sample checks", TurnInlayBackgroundOutcome.Completed) }),
                    Text("latest-answer", TurnInlayMessageRole.Assistant, "Review and background checks complete. The sample change is ready.",
                        new(null, "build") { FinishReason = "stop" }),
                ],
                BackgroundActivities = [new("image", TurnInlayBackgroundActivityKind.Image, "Independent image task", TurnInlayBackgroundActivityState.Running, FixtureTime)],
                Capabilities = RichCapabilities(kind),
            };
        }
        if (kind is ControlFixtureKind.PendingReplyLight or ControlFixtureKind.PendingReplyDark)
            return new SnapshotFakeSession
            {
                PendingApproval = new("fixture-pending", "vision-fixture-session", "read", ["src/**"], "fixture-call", "fixture-message", new Dictionary<string, string>())
                { SavePatterns = ["src/**"], Explanation = "Read the requested fixture files." },
                PendingReplyRelease = new(TaskCreationOptions.RunContinuationsAsynchronously),
                Capabilities = RichCapabilities(kind) with { SupportsApprovalHandling = true },
            };
        if (kind is ControlFixtureKind.PhaseOneSelectedLight or ControlFixtureKind.PhaseOneSelectedDark)
        {
            var messages = PhaseOneMessages().ToArray();
            var first = messages[0] with { Metadata = new(null, null) { Notice = new(TurnInlayNativeNoticeKind.InstructionLoad, "Loaded AGENTS.md") { InstructionSources = ["AGENTS.md"] } } };
            var second = first with { Id = "fixture-second", Parts = [new TurnInlayTextMessagePart("Complete second instruction body.")], Metadata = new(null, null) { Notice = new(TurnInlayNativeNoticeKind.InstructionLoad, "Loaded nested/AGENTS.md") { InstructionSources = ["nested/AGENTS.md"] } } };
            return new SnapshotFakeSession
            {
                _selectedFixtureMessages = [first, second, messages[2], messages[3]],
                _selectedFixtureRegion = new(first.Id, FixtureTime, "fixture-compact", FixtureTime.AddSeconds(1), 4, 4, "fixture-summary", "Earlier retained instructions"),
                Capabilities = RichCapabilities(kind) with { SupportsCompactionRecall = true },
            };
        }
        if (kind is ControlFixtureKind.PhaseOneFeedbackLight or ControlFixtureKind.PhaseOneFeedbackDark)
            return new SnapshotFakeSession
            {
                Messages = [new("fixture-unavailable", TurnInlayMessageRole.User, FixtureTime, [new TurnInlayFileMessagePart("", "application/pdf", "unavailable-document.pdf") { RetainedFile = new(null, "application/pdf", "unavailable-document.pdf") }], new(null, null), [], TurnInlayMessageActionAvailability.Copy)],
                PendingApproval = new("fixture-approval", "vision-fixture-session", "edit", ["src/**"], "fixture-call", "fixture-message", new Dictionary<string, string>()) { IsChildOwned = true, SavePatterns = ["src/**"], Explanation = "Update the requested fixture file." },
                Capabilities = RichCapabilities(kind) with { SupportsApprovalHandling = true },
            };
        if (kind is >= ControlFixtureKind.BackgroundActiveLight) return BackgroundSession(kind);
        var session = new SnapshotFakeSession
        {
            State = kind is ControlFixtureKind.SessionErrorLight or ControlFixtureKind.SessionErrorDark ? TurnInlaySessionState.Faulted
                : kind is ControlFixtureKind.ReasoningLines or ControlFixtureKind.ToolProjection ? TurnInlaySessionState.Running : TurnInlaySessionState.Ready,
            StatusText = kind == ControlFixtureKind.ReasoningLines ? "Thinking" : kind == ControlFixtureKind.ToolProjection ? "Running tools" : "Ready",
            CanCancel = kind is ControlFixtureKind.ReasoningLines or ControlFixtureKind.ToolProjection,
            LastError = kind is ControlFixtureKind.SessionErrorLight or ControlFixtureKind.SessionErrorDark
                ? "The runtime connection was lost. This conversation cannot accept another prompt until it is reattached; your unsent draft is preserved." : null,
            Messages = kind switch
            {
                ControlFixtureKind.MixedTranscript => MixedMessages(),
                ControlFixtureKind.PhaseOneLight or ControlFixtureKind.PhaseOneDark => PhaseOneMessages(),
                ControlFixtureKind.ReasoningLines => ReasoningMessages(),
                ControlFixtureKind.ToolProjection => ToolProjectionMessages(),
                ControlFixtureKind.RetryFailure => RetryMessages(false),
                ControlFixtureKind.RetrySuccess => RetryMessages(true),
                _ => BaselineMessages(),
            },
            ToolActivities = kind is ControlFixtureKind.ToolProjection or ControlFixtureKind.RetryFailure or ControlFixtureKind.RetrySuccess
                ? Array.Empty<TurnInlayToolActivity>()
                : [new TurnInlayToolActivity("fixture-call-alpha", "fixture-tool", TurnInlayToolStatus.Running, "Checking fixture", "Synthetic activity", FixtureTime)],
            ChildTaskLifecycles = kind == ControlFixtureKind.ToolProjection
                ? ToolProjectionLifecycles()
                : Array.Empty<TurnInlayChildTaskLifecycle>(),
            ChildTaskActivitySummaries = kind == ControlFixtureKind.ToolProjection
                ? ToolProjectionActivity()
                : new Dictionary<TurnInlaySessionBoundTaskKey, TurnInlayTaskActivitySummary>(),
        };
        session.Capabilities = RichCapabilities(kind);
        return session;
    }

    private static IReadOnlyList<TurnInlayMessage> PhaseOneMessages()
    {
        TurnInlayMessage Notice(string id, TurnInlayNativeNoticeKind kind, string label, string body) =>
            new(id, TurnInlayMessageRole.System, FixtureTime, [new TurnInlayTextMessagePart(body)],
                new(null, null) { Notice = new(kind, label) }, [], TurnInlayMessageActionAvailability.Copy);
        return [
            Notice("fixture-instructions", TurnInlayNativeNoticeKind.InstructionUpdate, "Instructions updated", "Complete fixture instruction text. This disclosure remains selectable and copyable without a body preview when collapsed."),
            Notice("fixture-skill", TurnInlayNativeNoticeKind.Skill, "Skill Review", "Complete fixture skill instructions."),
            Notice("fixture-system", TurnInlayNativeNoticeKind.Synthetic, "System message", "Inspectable internal fixture context."),
            new("fixture-file", TurnInlayMessageRole.User, FixtureTime,
                [new TurnInlayFileMessagePart("", "text/plain", "retained-document-with-a-long-descriptive-name.txt")
                { RetainedFile = new(Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("Fixture retained bytes")), "text/plain", "retained-document-with-a-long-descriptive-name.txt") }],
                new(null, null), [], TurnInlayMessageActionAvailability.Copy),
        ];
    }

    private static SnapshotFakeSession BackgroundSession(ControlFixtureKind kind)
    {
        var child = new TurnInlaySessionReference("fixture-child", "vision-fixture-session", "Review sample", null, "general", null, "fixture-launch", "fixture-call");
        var active = kind is ControlFixtureKind.BackgroundActiveLight or ControlFixtureKind.BackgroundActiveDark;
        var lifecycle = new TurnInlayChildTaskLifecycle(child, "vision-fixture-session", "fixture-launch", "fixture-call", TurnInlayToolStatus.Running, FixtureTime)
        {
            Authority = TurnInlayTaskBindingAuthority.ExactLiveOrigin, OriginAgent = "general", OriginBackground = true,
            InputClassification = TurnInlayTaskInputClassification.Fresh,
        };
        TurnInlayMessage Result(string id, string title, TurnInlayBackgroundOutcome outcome, bool queued, TurnInlaySessionReference? target = null) =>
            new(id, TurnInlayMessageRole.User, FixtureTime,
                [new TurnInlayTextMessagePart("Sample result\nAll fixture files checked.\nNo changes required.\nComplete result retained for copy and model input.") { IsSynthetic = true }],
                new(null, null)
                {
                    PendingInput = queued ? new(id, TurnInlayPromptDelivery.Steer, TurnInlayPendingInputStatus.Queued, "notice") : null,
                    BackgroundResult = new(target is null ? TurnInlayBackgroundActivityKind.Shell : TurnInlayBackgroundActivityKind.Subagent, title, outcome, target),
                }, [], TurnInlayMessageActionAvailability.Copy);
        return new SnapshotFakeSession
        {
            Messages = active ? [new("fixture-launch", TurnInlayMessageRole.Assistant, FixtureTime,
                [new TurnInlayToolMessagePart("fixture-call", "task", TurnInlayToolStatus.Completed, "Review sample", "Launched", null),
                 new TurnInlayTextMessagePart("The parent is ready. Background work continues independently.")], new(null, null) { CompletedAt = FixtureTime }, [], TurnInlayMessageActionAvailability.Copy)]
                : [Result("queued-result", "Review sample with a longer descriptive title", TurnInlayBackgroundOutcome.Completed, true, child),
                   Result("failed-result", "Build sample", TurnInlayBackgroundOutcome.Error, true),
                   Result("cancelled-result", "Cancelled sample", TurnInlayBackgroundOutcome.Cancelled, false),
                   Result("compacted-result", "Prior review", TurnInlayBackgroundOutcome.Compacted, false)],
            ChildTaskLifecycles = active ? [lifecycle] : [],
            BackgroundActivities = active ? [
                new("shell", TurnInlayBackgroundActivityKind.Shell, "Build sample with a long descriptive command title", TurnInlayBackgroundActivityState.Running, FixtureTime),
                new("child", TurnInlayBackgroundActivityKind.Subagent, "Review sample", TurnInlayBackgroundActivityState.WaitingForQuestion, FixtureTime, child) { TaskKey = new("vision-fixture-session", "fixture-launch", "fixture-call") },
                new("image", TurnInlayBackgroundActivityKind.Image, "Render sample image", TurnInlayBackgroundActivityState.Running, FixtureTime)] : [],
            Capabilities = RichCapabilities(kind),
        };
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    private static IReadOnlyList<TurnInlayMessage> RetryMessages(bool success)
    {
        var reason = new TurnInlayMessageFailure("APIError", "The provider connection was interrupted. Partial output is preserved; no files or tool results were rolled back.", false);
        var marker = new TurnInlayRetryMessagePart("fixture-retry", 1, 1, reason, FixtureTime, FixtureTime.AddSeconds(2),
            success ? TurnInlayRetryDisposition.Completed : TurnInlayRetryDisposition.Exhausted);
        return [
            new("fixture-user", TurnInlayMessageRole.User, FixtureTime,
                [new TurnInlayTextMessagePart("Explain the fixture result.")], new(null, null), [], TurnInlayMessageActionAvailability.Copy),
            new("fixture-retrying", TurnInlayMessageRole.Assistant, FixtureTime,
                [new TurnInlayReasoningMessagePart("**Checking the initial result**") { StartedAt = FixtureTime, CompletedAt = FixtureTime.AddSeconds(1) },
                 new TurnInlayTextMessagePart("Partial result from the first attempt.", TurnInlayTextFormat.Markdown), marker,
                 new TurnInlayReasoningMessagePart("**Checking the retry result**") { StartedAt = FixtureTime.AddSeconds(2), CompletedAt = FixtureTime.AddSeconds(3) },
                 new TurnInlayTextMessagePart(success ? "The retry completed successfully." : "Partial result from the retry.", TurnInlayTextFormat.Markdown)],
                new(null, null) { FinishReason = success ? "stop" : null, CompletedAt = FixtureTime.AddSeconds(3), Failure = success ? null : reason },
                [], TurnInlayMessageActionAvailability.Copy),
        ];
    }

    public Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }

    public Task SubmitAsync(string text, CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }

    public Task CancelAsync(CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }

    public Task RetryLastTurnAsync(CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }

    public Task SetModelAsync(TurnInlayModelSelection selection, CancellationToken cancellationToken = default)
    {
        Capabilities = Capabilities with
        {
            CurrentModel = selection,
            CurrentVariant = selection.Variant,
            AvailableVariants = Capabilities.AvailableModels.FirstOrDefault(model => model.ProviderId == selection.ProviderId && model.ModelId == selection.ModelId)?.Variants ?? Array.Empty<string>(),
        };
        Changed?.Invoke(this, new TurnInlaySessionChangedEventArgs(TurnInlaySessionChangeKind.Capabilities));
        return Task.CompletedTask;
    }

    public Task SetVariantAsync(string? variant, CancellationToken cancellationToken = default)
    {
        Capabilities = Capabilities with
        {
            CurrentVariant = variant,
            CurrentModel = Capabilities.CurrentModel is null ? null : Capabilities.CurrentModel with { Variant = variant },
        };
        Changed?.Invoke(this, new TurnInlaySessionChangedEventArgs(TurnInlaySessionChangeKind.Capabilities));
        return Task.CompletedTask;
    }

    public Task RespondToApprovalAsync(TurnInlayApprovalDecision decision, CancellationToken cancellationToken = default)
    {
        return PendingReplyRelease?.Task ?? Task.CompletedTask;
    }

    public Task RespondToQuestionAsync(TurnInlayQuestionResponse response, CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }

    public Task RejectQuestionAsync(string requestId, CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }

    public Task SetAgentAsync(string agentName, CancellationToken cancellationToken = default)
    {
        Capabilities = Capabilities with { CurrentAgent = agentName };
        Changed?.Invoke(this, new TurnInlaySessionChangedEventArgs(TurnInlaySessionChangeKind.Capabilities));
        return Task.CompletedTask;
    }

    private static TurnInlaySessionCapabilities RichCapabilities(ControlFixtureKind kind)
    {
        var models = new[]
        {
            new TurnInlayModelOption("fixture-alpha", "model-north", "VISION_MODEL_NORTH", ["low", "high"], true)
            {
                ProviderName = "VISION_PROVIDER_ALPHA",
                ContextWindowTokens = 120_000,
            },
            new TurnInlayModelOption("fixture-alpha", "model-south", "VISION_MODEL_SOUTH", ["low", "high"], true)
            {
                ProviderName = "VISION_PROVIDER_ALPHA",
                ContextWindowTokens = 96_000,
            },
            new TurnInlayModelOption("fixture-beta", "model-east", "VISION_MODEL_EAST", ["review"], true)
            {
                ProviderName = "VISION_PROVIDER_BETA",
                ContextWindowTokens = 64_000,
            },
        };

        return new TurnInlaySessionCapabilities
        {
            SupportsModelSelection = true,
            SupportsVariantSelection = true,
            SupportsMarkdown = true,
            SupportsReasoning = true,
            SupportsCompactionMarkers = true,
            SupportsDiagnostics = true,
            SupportsMessageActions = true,
            SupportsAgentSelection = true,
            SupportsAgentMentions = true,
            SupportsFileMentions = true,
            SupportsSlashCommands = true,
            SupportsShellCommands = true,
            SupportsRuntimeActions = true,
            SupportsTaskProgress = true,
            SupportsChildSessions = kind == ControlFixtureKind.ToolProjection,
            ChildSessions = kind == ControlFixtureKind.ToolProjection
                ? ToolProjectionLifecycles()
                    .Select(static lifecycle => lifecycle.ChildSession)
                    .Where(static child => !string.IsNullOrWhiteSpace(child.SessionId))
                    .ToArray()
                : Array.Empty<TurnInlaySessionReference>(),
            AvailableModels = models,
            CurrentModel = new TurnInlayModelSelection("fixture-alpha", "model-north", "low"),
            AvailableVariants = ["low", "high"],
            CurrentVariant = "low",
            AvailableAgents =
            [
                new TurnInlayAgentOption("VISION_AGENT_ALPHA", "Synthetic primary fixture agent", TurnInlayAgentMode.Primary, true, false),
                new TurnInlayAgentOption("VISION_AGENT_BETA", "Synthetic planning fixture agent", TurnInlayAgentMode.Primary, true, false),
                new TurnInlayAgentOption("VISION_AGENT_GAMMA", "Synthetic subagent fixture", TurnInlayAgentMode.Subagent, true, false),
            ],
            CurrentAgent = "VISION_AGENT_ALPHA",
            AvailableCommands =
            [
                new TurnInlayCommandOption("fixture-review", "Synthetic command for UI density", TurnInlayCommandSource.RuntimeCommand),
                new TurnInlayCommandOption("fixture-check", "Synthetic command for menu density", TurnInlayCommandSource.RuntimeCommand),
            ],
            RuntimeActions =
            [
                new TurnInlayRuntimeActionOption(TurnInlayRuntimeActionKind.Compact, "Compact fixture"),
                new TurnInlayRuntimeActionOption(TurnInlayRuntimeActionKind.Fork, "Fork fixture"),
            ],
            TodoItems = kind == ControlFixtureKind.MixedTranscript
                ? [new TurnInlayTodoItem("Inspect sanitized UI capture", TurnInlayTodoStatus.InProgress, TurnInlayTodoPriority.Medium)]
                : Array.Empty<TurnInlayTodoItem>(),
        };
    }

    private static IReadOnlyList<TurnInlayMessage> BaselineMessages()
    {
        return
        [
            Message("fixture-user-alpha", TurnInlayMessageRole.User, "Prepare sanitized visual fixture data."),
            new TurnInlayMessage(
                "fixture-assistant-alpha",
                TurnInlayMessageRole.Assistant,
                FixtureTime.AddMinutes(1),
                [new TurnInlayTextMessagePart("Fixture controls are ready for dropdown and flyout capture.")],
                new TurnInlayMessageMetadata(new TurnInlayModelSelection("fixture-alpha", "model-north", "low"), "VISION_AGENT_ALPHA") { FinishReason = "stop" },
                [new TurnInlayDiagnosticItem("fixture.mode", "ui-snapshot")],
                TurnInlayMessageActionAvailability.Copy),
        ];
    }

    private static IReadOnlyList<TurnInlayMessage> MixedMessages()
    {
        return
        [
            Message("fixture-user-mixed", TurnInlayMessageRole.User, "Review the synthetic control layout and note popup coverage."),
            new TurnInlayMessage(
                "fixture-assistant-mixed",
                TurnInlayMessageRole.Assistant,
                FixtureTime.AddMinutes(1),
                [
                    new TurnInlayTextMessagePart("# Fixture Review\n\n- check composer density\n- check selector chrome\n\n```text\nVISION_CODE_MARKER=present\n```", TurnInlayTextFormat.Markdown),
                    new TurnInlayReasoningMessagePart("Synthetic reasoning marker for expanded transcript density."),
                    new TurnInlayToolMessagePart("fixture-call-alpha", "fixture-tool", TurnInlayToolStatus.Completed, "Synthetic tool", "Captured fixture rows", null)
                    {
                        Input = "{ \"fixture\": true }",
                        DisplayDescriptor = new TurnInlayToolDisplayDescriptor("fixture-tool", "Synthetic tool", "completed")
                        {
                            Details =
                            [
                                new TurnInlayToolDisplayDetailDescriptor("Marker", "VISION_TOOL_DETAIL"),
                                new TurnInlayToolDisplayDetailDescriptor("Scope", "sanitized fixture only"),
                            ],
                        },
                    },
                    new TurnInlayFileMessagePart("fixture://redacted-note", "text/plain", "redacted-note.txt"),
                ],
                new TurnInlayMessageMetadata(new TurnInlayModelSelection("fixture-alpha", "model-north", "low"), "VISION_AGENT_ALPHA") { FinishReason = "tool-calls" },
                [new TurnInlayDiagnosticItem("fixture.render", "mixed")],
                TurnInlayMessageActionAvailability.Copy),
            Message("fixture-user-tail", TurnInlayMessageRole.User, "Continue with sanitized snapshot capture."),
        ];
    }

    internal static string ToolProjectionActiveActivityTitle { get; } =
        "Scanning fixture/e\u0301/😀/" + new string((char)0x57, 72) + "/ending/Result😀.cs";

    private static IReadOnlyList<TurnInlayMessage> ToolProjectionMessages()
    {
        var longPath = "fixture/" + new string('x', 190) + "/result.txt";
        return
        [
            new TurnInlayMessage(
                "fixture-assistant-tools",
                TurnInlayMessageRole.Assistant,
                FixtureTime.AddMinutes(1),
                [
                    Tool("task-active", "task", TurnInlayToolStatus.Running, "Active task", facts: new() { Description = "inspect projection", SubagentType = "explore", Background = false, TaskInputClassification = TurnInlayTaskInputClassification.Fresh }),
                    Tool("task-pending", "task", TurnInlayToolStatus.Pending, "Pending task", facts: new() { Description = "await projection " + new string('W', 90) + " ending", SubagentType = "general", Background = false, TaskInputClassification = TurnInlayTaskInputClassification.Fresh }),
                    Tool("task-completed", "task", TurnInlayToolStatus.Completed, "Completed task", facts: new() { Description = "mutable description", SubagentType = "general", Background = false, TaskInputClassification = TurnInlayTaskInputClassification.Fresh }),
                    Tool("task-error", "task", TurnInlayToolStatus.Error, "Error task", error: "Synthetic fixture error", facts: new() { Description = "check error path", SubagentType = "reviewer", Background = false, TaskInputClassification = TurnInlayTaskInputClassification.Fresh }),
                    Tool("task-resumed", "task", TurnInlayToolStatus.Completed, "Resumed task", facts: new() { Description = "resume prior child", SubagentType = "general", Background = false, TaskInputClassification = TurnInlayTaskInputClassification.Supplied }),
                    Tool("task-pending-placeholder", "task", TurnInlayToolStatus.Pending, "Untrusted pending title", facts: new() { Description = "untrusted pending description", SubagentType = "untrusted-agent", Background = false, TaskInputClassification = TurnInlayTaskInputClassification.Fresh }) with
                    {
                        DisplayDescriptor = new TurnInlayToolDisplayDescriptor(null, null, "Untrusted pending descriptor"),
                    },
                    Tool("task-generic", "task", TurnInlayToolStatus.Completed, "Generic task", facts: new() { Description = "must remain generic", SubagentType = "general", Background = false, TaskInputClassification = TurnInlayTaskInputClassification.Fresh }),
                    Tool("tool-bash", "bash", TurnInlayToolStatus.Running, "Compile fixture", input: "{\"command\":\"dotnet build Fixture.sln\"}", output: "Synthetic build output", facts: new() { Description = "compile fixture", Command = "dotnet build Fixture.sln" }),
                    Tool("tool-glob-zero", "glob", TurnInlayToolStatus.Completed, facts: new() { Pattern = "**/*.axaml", Path = "fixture", MatchCount = 0 }),
                    Tool("tool-glob-one", "glob", TurnInlayToolStatus.Completed, facts: new() { Pattern = "*.cs", Path = "fixture", MatchCount = 1 }),
                    Tool("tool-grep-many", "grep", TurnInlayToolStatus.Completed, facts: new() { Pattern = "TODO", Path = "fixture", MatchCount = 12 }),
                    Tool("tool-read", "read", TurnInlayToolStatus.Pending, facts: new() { FilePath = "fixture/README.md", Offset = 4, Limit = 20 }),
                    Tool("tool-webfetch", "webfetch", TurnInlayToolStatus.Completed, facts: new() { Url = "https://example.test/fixture" }),
                    Tool("tool-websearch", "websearch", TurnInlayToolStatus.Completed, facts: new() { Query = "sanitized fixture query", SearchProvider = "Parallel Web Search" }),
                    Tool("tool-write", "write", TurnInlayToolStatus.Completed, facts: new() { FilePath = "fixture/generated-output.txt" }),
                    Tool("tool-edit", "edit", TurnInlayToolStatus.Completed, facts: new() { FilePath = longPath, ReplaceAll = false }),
                    Tool("tool-generic", "plugin.fixture", TurnInlayToolStatus.Completed, "Safe fixture title", input: "{\"secret\":\"must-not-project\"}"),
                    Tool("tool-generic-error", "plugin.fixture-error", TurnInlayToolStatus.Error, "Safe error fixture", error: "Synthetic generic error"),
                ],
                new TurnInlayMessageMetadata(new TurnInlayModelSelection("fixture-alpha", "model-north", "low"), "VISION_AGENT_ALPHA") { FinishReason = "tool-calls" },
                Array.Empty<TurnInlayDiagnosticItem>(),
                TurnInlayMessageActionAvailability.Copy),
        ];
    }

    private static TurnInlayToolMessagePart Tool(
        string callId,
        string name,
        TurnInlayToolStatus status,
        string? title = null,
        string? input = null,
        string? output = null,
        string? error = null,
        TurnInlayToolPresentationFacts? facts = null)
    {
        return new TurnInlayToolMessagePart(callId, name, status, title, output, error)
        {
            Input = input,
            PresentationFacts = facts,
        };
    }

    private static IReadOnlyList<TurnInlayChildTaskLifecycle> ToolProjectionLifecycles()
    {
        return
        [
            TaskLifecycle("task-active", "child-active", TurnInlayToolStatus.Running, TurnInlayTaskBindingAuthority.ExactLiveOrigin, "explore", TurnInlayTaskInputClassification.Fresh),
            TaskLifecycle("task-pending", "child-pending", TurnInlayToolStatus.Pending, TurnInlayTaskBindingAuthority.ExactLiveOrigin, "general", TurnInlayTaskInputClassification.Fresh),
            TaskLifecycle("task-completed", string.Empty, TurnInlayToolStatus.Completed, TurnInlayTaskBindingAuthority.VerifiedCompletedReceipt, "general", TurnInlayTaskInputClassification.Fresh, "verify fixture"),
            TaskLifecycle("task-error", "child-error", TurnInlayToolStatus.Error, TurnInlayTaskBindingAuthority.ExactLiveOrigin, "reviewer", TurnInlayTaskInputClassification.Fresh),
            TaskLifecycle("task-resumed", "child-resumed", TurnInlayToolStatus.Completed, TurnInlayTaskBindingAuthority.ExactLiveOrigin, "general", TurnInlayTaskInputClassification.Supplied),
        ];
    }

    private static TurnInlayChildTaskLifecycle TaskLifecycle(
        string callId,
        string childId,
        TurnInlayToolStatus status,
        TurnInlayTaskBindingAuthority authority,
        string agent,
        TurnInlayTaskInputClassification classification,
        string? verifiedDescription = null)
    {
        return new TurnInlayChildTaskLifecycle(
            new TurnInlaySessionReference(childId, "vision-fixture-session", childId, null, agent, null, "fixture-assistant-tools", callId),
            "vision-fixture-session",
            "fixture-assistant-tools",
            callId,
            status,
            FixtureTime.AddMinutes(1))
        {
            Authority = authority,
            OriginAgent = agent,
            OriginBackground = false,
            VerifiedDescription = verifiedDescription,
            InputClassification = classification,
        };
    }

    private static IReadOnlyDictionary<TurnInlaySessionBoundTaskKey, TurnInlayTaskActivitySummary> ToolProjectionActivity()
    {
        return new Dictionary<TurnInlaySessionBoundTaskKey, TurnInlayTaskActivitySummary>
        {
            [new("vision-fixture-session", "fixture-assistant-tools", "task-active")] = new("glob", TurnInlayToolStatus.Running, ToolProjectionActiveActivityTitle, FixtureTime)
            {
                Kind = TurnInlayTaskActivitySummaryKind.Tool,
            },
            [new("vision-fixture-session", "fixture-assistant-tools", "task-completed")] = new("task", TurnInlayToolStatus.Completed, null, FixtureTime)
            {
                Kind = TurnInlayTaskActivitySummaryKind.FinalSummary,
                ToolCallCount = 12,
                Duration = TimeSpan.FromSeconds(65),
            },
        };
    }

    private static IReadOnlyList<TurnInlayMessage> ReasoningMessages()
    {
        var start = FixtureTime.AddMinutes(1);
        return
        [
            Message("fixture-user-reasoning", TurnInlayMessageRole.User, "Inspect sanitized reasoning-line presentation."),
            new TurnInlayMessage(
                "fixture-assistant-reasoning",
                TurnInlayMessageRole.Assistant,
                start,
                [
                    new TurnInlayReasoningMessagePart("**Collapsed fixture**\n\nCompact completed reasoning body.")
                    {
                        StartedAt = start,
                        CompletedAt = start.AddMilliseconds(72),
                    },
                    new TurnInlayReasoningMessagePart("Expanded fixture title-free reasoning body remains selectable with sanitized fixture-only content.")
                    {
                        StartedAt = start.AddSeconds(1),
                        CompletedAt = start.AddSeconds(14.7),
                    },
                    new TurnInlayReasoningMessagePart("**Active fixture**\n\nLive reasoning remains in progress.")
                    {
                        StartedAt = start.AddSeconds(15),
                    },
                    new TurnInlayReasoningMessagePart("**A deliberately long reasoning fixture title that trims before the visible copy action at narrow width**\n\nLong-title fixture body."),
                    new TurnInlayReasoningMessagePart("Title-free reasoning body remains selectable when expanded."),
                ],
                new TurnInlayMessageMetadata(new TurnInlayModelSelection("fixture-alpha", "model-north", "low"), "VISION_AGENT_ALPHA"),
                Array.Empty<TurnInlayDiagnosticItem>(),
                TurnInlayMessageActionAvailability.Copy),
        ];
    }

    private static TurnInlayMessage Message(string id, TurnInlayMessageRole role, string text)
    {
        return new TurnInlayMessage(
            id,
            role,
            FixtureTime,
            [new TurnInlayTextMessagePart(text)],
            new TurnInlayMessageMetadata(null, null),
            Array.Empty<TurnInlayDiagnosticItem>(),
            TurnInlayMessageActionAvailability.Copy);
    }
}

internal sealed record PopupProof(string Status, string Message)
{
    [JsonIgnore]
    public bool IsFailed => string.Equals(Status, "failed", StringComparison.Ordinal);

    public static PopupProof NotApplicable { get; } = new("not-applicable", "Target has no popup/flyout proof requirement.");

    public static PopupProof Open(string message)
    {
        return new PopupProof("open-state-observed", message);
    }

    public static PopupProof Failed(string message)
    {
        return new PopupProof("failed", message);
    }
}

internal enum SnapshotStatus
{
    Captured,
    Failed,
    Skipped,
}

internal sealed record SnapshotManifest(
    string RunId,
    SnapshotEnvironment Environment,
    IReadOnlyList<SnapshotManifestEntry> Entries);

internal sealed record SnapshotManifestEntry(
    string TargetId,
    string RequestedDipSize,
    string? ActualPngPixelSize,
    SnapshotStatus Status,
    string? OutputPath,
    string Message,
    PopupProof PopupProof,
    string ReviewerNotes,
    SnapshotCaptureMetadata Capture)
{
    public static SnapshotManifestEntry Captured(SnapshotTarget target, SnapshotSize size, PixelSize pixelSize, string outputPath, PopupProof popupProof)
    {
        return new SnapshotManifestEntry(
            target.Id,
            size.ToString(),
            $"{pixelSize.Width}x{pixelSize.Height}",
            SnapshotStatus.Captured,
            outputPath,
            "Captured with Avalonia.Headless Skia rendered-frame route.",
            popupProof,
            "Review the PNG for marker text and dropdown/flyout pixels; this is not a golden approval.",
            SnapshotCaptureMetadata.For(size, $"{pixelSize.Width}x{pixelSize.Height}"));
    }

    public static SnapshotManifestEntry Failed(SnapshotTarget target, SnapshotSize size, PopupProof popupProof, string message)
    {
        return new SnapshotManifestEntry(
            target.Id,
            size.ToString(),
            null,
            SnapshotStatus.Failed,
            null,
            message,
            popupProof,
            "No visual acceptance can be inferred for this failed capture.",
            SnapshotCaptureMetadata.For(size, null));
    }

    public static SnapshotManifestEntry Skipped(SnapshotTarget target, SnapshotSize size, string message)
    {
        return new SnapshotManifestEntry(
            target.Id,
            size.ToString(),
            null,
            SnapshotStatus.Skipped,
            null,
            message,
            PopupProof.NotApplicable,
            "Skipped target; no PNG was generated.",
            SnapshotCaptureMetadata.For(size, null));
    }
}

internal sealed record SnapshotCaptureMetadata(
    string RequestedDipSize,
    string? ActualPngPixelSize,
    double RenderScaling,
    string Dpi,
    string Theme,
    string CaptureRoute)
{
    public static SnapshotCaptureMetadata For(SnapshotSize requested, string? actual)
    {
        return new SnapshotCaptureMetadata(
            requested.ToString(),
            actual,
            1,
            "96dpi-equivalent at render scaling 1",
            "Avalonia FluentTheme",
            "Avalonia.Headless + Avalonia.Skia + TopLevel.CaptureRenderedFrame");
    }
}

internal sealed record SnapshotEnvironment(
    string OperatingSystem,
    string RuntimeIdentifier,
    string DotNetVersion,
    string AvaloniaVersion)
{
    public static SnapshotEnvironment Create()
    {
        return new SnapshotEnvironment(
            RuntimeInformation.OSDescription,
            RuntimeInformation.RuntimeIdentifier,
            RuntimeInformation.FrameworkDescription,
            typeof(Application).Assembly.GetName().Version?.ToString() ?? "unknown");
    }
}

internal static class GalleryWriter
{
    public static string Build(SnapshotManifest manifest)
    {
        var builder = new StringBuilder();
        builder.AppendLine("<!doctype html>");
        builder.AppendLine("<html lang=\"en\">");
        builder.AppendLine("<head>");
        builder.AppendLine("<meta charset=\"utf-8\">");
        builder.AppendLine("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">");
        builder.AppendLine("<title>TurnInlay UI Snapshots</title>");
        builder.AppendLine("<style>");
        builder.AppendLine("body{margin:0;background:#0f141d;color:#dce6f5;font:14px/1.45 system-ui,-apple-system,BlinkMacSystemFont,'Segoe UI',sans-serif}main{padding:24px}h1{font-size:24px;margin:0 0 8px}.meta{color:#9eacc0;margin-bottom:24px}.grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(320px,1fr));gap:18px}.card{border:1px solid #2a3547;border-radius:14px;background:#151c27;padding:14px}.card h2{font-size:15px;margin:0 0 8px}.facts{color:#aebbd0;font-size:12px;margin-bottom:10px}.failed{color:#ffb4a8}.skipped{color:#ffd58a}img{display:block;width:100%;height:auto;border:1px solid #324055;border-radius:10px;background:#070a0f}.note{font-size:12px;color:#9eacc0;margin-top:10px;white-space:pre-wrap}");
        builder.AppendLine("</style>");
        builder.AppendLine("</head>");
        builder.AppendLine("<body><main>");
        builder.AppendLine("<h1>TurnInlay UI Snapshots</h1>");
        builder.Append("<div class=\"meta\">Run ").Append(Html(manifest.RunId)).Append(" · ").Append(Html(manifest.Environment.RuntimeIdentifier)).Append(" · ").Append(Html(manifest.Environment.DotNetVersion)).AppendLine("</div>");
        builder.AppendLine("<section class=\"grid\">");

        foreach (var entry in manifest.Entries.OrderBy(entry => entry.TargetId, StringComparer.Ordinal).ThenBy(entry => entry.RequestedDipSize, StringComparer.Ordinal))
        {
            var statusClass = entry.Status switch
            {
                SnapshotStatus.Failed => "failed",
                SnapshotStatus.Skipped => "skipped",
                _ => string.Empty,
            };
            builder.AppendLine("<article class=\"card\">");
            builder.Append("<h2>").Append(Html(entry.TargetId)).Append(" · ").Append(Html(entry.RequestedDipSize)).AppendLine("</h2>");
            builder.Append("<div class=\"facts ").Append(statusClass).Append("\">").Append(Html(entry.Status.ToString().ToLowerInvariant())).Append(" · popup proof: ").Append(Html(entry.PopupProof.Status)).AppendLine("</div>");
            if (!string.IsNullOrWhiteSpace(entry.OutputPath))
            {
                builder.Append("<img src=\"").Append(HtmlAttribute(entry.OutputPath)).Append("\" alt=\"").Append(HtmlAttribute($"{entry.TargetId} {entry.RequestedDipSize}")).AppendLine("\">");
            }

            builder.Append("<div class=\"note\">").Append(Html(entry.Message)).Append("\n").Append(Html(entry.PopupProof.Message)).Append("\n").Append(Html(entry.ReviewerNotes)).AppendLine("</div>");
            builder.AppendLine("</article>");
        }

        builder.AppendLine("</section>");
        builder.AppendLine("</main></body></html>");
        return builder.ToString();
    }

    private static string Html(string value)
    {
        return HtmlEncoder.Default.Encode(value);
    }

    private static string HtmlAttribute(string value)
    {
        return HtmlEncoder.Default.Encode(value);
    }
}
