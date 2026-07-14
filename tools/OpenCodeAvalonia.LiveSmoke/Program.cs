using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Avalonia.Controls;
using Avalonia.Headless;
using OpenCodeAvalonia.Controls;
using OpenCodeAvalonia.Core;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.LiveSmoke;

internal static class Program
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public static async Task<int> Main(string[] args)
    {
        if (!LiveSmokeOptions.TryParse(args, out var options, out var parseError))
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

        if (!Directory.Exists(options.WorkspacePath))
        {
            Console.Error.WriteLine("The requested workspace directory does not exist.");
            return 2;
        }

        if (options.SidecarRoot is not null && !File.Exists(options.SidecarRoot) && !Directory.Exists(options.SidecarRoot))
        {
            Console.Error.WriteLine("The requested sidecar root does not exist.");
            return 2;
        }

        var runId = DateTimeOffset.UtcNow.ToString("yyyyMMdd-HHmmssfff") + "-" + Guid.NewGuid().ToString("N")[..8];
        var runRoot = Path.Combine(options.OutputRoot, runId);
        Directory.CreateDirectory(runRoot);
        PreparedLiveSmokeProfile? profile = null;
        LiveSmokeSubmissionEvidence? submission = null;
        var startedUtc = DateTimeOffset.UtcNow;
        string? finalError = null;

        try
        {
            profile = LiveSmokeProfile.Prepare(options.SourceProfileRoot, runRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", "0");
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", options.SidecarRoot ?? AppContext.BaseDirectory);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_STREAM_DIAGNOSTICS", "1");
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", "1");
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_AUTOUPDATE", "1");

            Console.Error.WriteLine("Starting opt-in real-provider Avalonia.Headless Live Smoke observation.");
            using var headless = HeadlessUnitTestSession.StartNew(typeof(LiveSmokeApp), AvaloniaTestIsolationLevel.PerTest);
            submission = await headless.Dispatch(
                () => RunAsync(options, profile, runRoot),
                CancellationToken.None);
            finalError = submission.Error;
        }
        catch (Exception exception)
        {
            finalError = exception.Message;
        }

        var completed = submission?.Completed == true;
        var evidence = new LiveSmokeEvidence(
            runId,
            startedUtc,
            DateTimeOffset.UtcNow,
            options.Prompt,
            options.Agent,
            $"{options.ProviderId}/{options.ModelId}",
            options.Variant,
            submission?.ParentSubmitted == true ? 1 : 0,
            completed,
            profile?.ConfigFileCount ?? 0,
            profile is not null,
            submission,
            completed ? null : finalError ?? "The Live Smoke observation did not complete.");
        await File.WriteAllTextAsync(
            Path.Combine(runRoot, "evidence.json"),
            JsonSerializer.Serialize(evidence, JsonOptions));

        Console.Error.WriteLine($"Live Smoke evidence: {runRoot}");
        if (!completed)
        {
            Console.Error.WriteLine(evidence.Error);
            return 1;
        }

        Console.Error.WriteLine("Live Smoke observation completed after one parent submission.");
        return 0;
    }

    private static async Task<LiveSmokeSubmissionEvidence> RunAsync(
        LiveSmokeOptions options,
        PreparedLiveSmokeProfile profile,
        string runRoot)
    {
        var control = new OpenCodeControl
        {
            StartupMode = OpenCodeControlStartupMode.HostManaged,
            HeaderTitle = "Live Smoke",
        };
        var window = new Window
        {
            Width = 900,
            Height = 700,
            Content = control,
        };
        var uiHost = new LiveSmokeUiHost(window, control);
        var frames = new List<LiveSmokeFrameEvidence>();
        var tokens = new LiveSmokeDiagnosticTokenMap();
        LiveSmokeDiagnosticCollector? diagnosticCollector = null;
        IOpenCodeSession? session = null;
        var submitted = false;
        window.Show();

        try
        {
            using var timeoutCts = new CancellationTokenSource(options.Timeout);
            var cancellationToken = timeoutCts.Token;
            Console.Error.WriteLine("Initializing selected sidecar/runtime.");
            session = await OpenCodeRuntime.StartSessionAsync(
                new OpenCodeRuntimeConfiguration
                {
                    WorkspacePath = options.WorkspacePath,
                    CreateSessionOnStart = true,
                    RestoreLatestAutosaveOnStart = false,
                    SessionTitle = "OpenCodeAvalonia Live Smoke",
                    PreferredAgent = options.Agent,
                    PreferredModel = new OpenCodeModelSelection(options.ProviderId, options.ModelId, options.Variant),
                },
                profile.RuntimeStorageRoot,
                OpenCodePersistenceOptions.Disabled,
                cancellationToken);
            Console.Error.WriteLine("Verifying exact live catalog target.");
            var selection = LiveSmokeValidation.RequireExactSelection(
                session.Capabilities,
                options.Agent,
                options.ProviderId,
                options.ModelId,
                options.Variant);
            uiHost.Attach(session);

            await CaptureFrameAsync(0, "before-submit", runRoot, session, control, uiHost, tokens, frames, null, cancellationToken);
            var existingAssistantIds = session.Messages
                .Where(message => message.Role == OpenCodeMessageRole.Assistant)
                .Select(message => message.Id)
                .ToHashSet(StringComparer.Ordinal);
            var initialMessageCount = session.Messages.Count;

            diagnosticCollector = new LiveSmokeDiagnosticCollector(tokens, DateTimeOffset.UtcNow);
            submitted = true;
            Console.Error.WriteLine("Submitting one parent prompt for observation.");
            await ((IOpenCodePromptSubmissionSession)session).SubmitAsync(
                new OpenCodePromptSubmission(options.Prompt, Array.Empty<OpenCodePromptAttachment>())
                {
                    Agent = options.Agent,
                    Model = selection,
                    Variant = options.Variant,
                },
                cancellationToken);

            var response = await ObserveUntilTerminalAsync(
                session,
                control,
                uiHost,
                tokens,
                existingAssistantIds,
                initialMessageCount,
                runRoot,
                frames,
                diagnosticCollector,
                cancellationToken);
            var responseText = response is null ? null : LiveSmokeValidation.ReadText(response);
            bool? exactMetadata = response is null
                ? null
                : LiveSmokeValidation.HasExactResponseMetadata(response, options.Agent, selection);
            await diagnosticCollector.CaptureAsync(control, session, cancellationToken);
            await diagnosticCollector.CaptureChildMessagesAsync(session, cancellationToken);
            var diagnostics = diagnosticCollector.ToEvidence();

            if (!string.IsNullOrWhiteSpace(responseText))
            {
                Console.WriteLine(responseText);
            }

            return new LiveSmokeSubmissionEvidence(
                true,
                true,
                session.State,
                responseText,
                exactMetadata,
                frames,
                diagnostics,
                null);
        }
        catch (OperationCanceledException)
        {
            var error = $"Observation timed out after {options.Timeout.TotalSeconds:0} seconds.";
            return new LiveSmokeSubmissionEvidence(
                false,
                submitted,
                session?.State,
                null,
                null,
                frames,
                await TryCaptureDiagnosticsAsync(control, session, diagnosticCollector),
                error);
        }
        catch (Exception exception)
        {
            return new LiveSmokeSubmissionEvidence(
                false,
                submitted,
                session?.State,
                null,
                null,
                frames,
                await TryCaptureDiagnosticsAsync(control, session, diagnosticCollector),
                exception.Message);
        }
        finally
        {
            if (session is not null)
            {
                try
                {
                    await uiHost.ResetAsync(CancellationToken.None);
                }
                finally
                {
                    await session.DisposeAsync();
                }
            }

            await uiHost.CloseAsync();
        }
    }

    private static async Task<OpenCodeMessage?> ObserveUntilTerminalAsync(
        IOpenCodeSession session,
        OpenCodeControl control,
        LiveSmokeUiHost uiHost,
        LiveSmokeDiagnosticTokenMap tokens,
        IReadOnlySet<string> existingAssistantIds,
        int initialMessageCount,
        string runRoot,
        List<LiveSmokeFrameEvidence> frames,
        LiveSmokeDiagnosticCollector diagnosticCollector,
        CancellationToken cancellationToken)
    {
        const int maximumFrames = 600;
        var stopwatch = Stopwatch.StartNew();
        var nextCapture = TimeSpan.Zero;
        var observedRunActivity = false;
        OpenCodeMessage? latestAssistant = null;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (session.State == OpenCodeSessionState.Faulted)
            {
                throw new InvalidOperationException(session.LastError ?? "The runtime entered a faulted state.");
            }

            latestAssistant = session.Messages
                .Where(message => message.Role == OpenCodeMessageRole.Assistant
                    && !existingAssistantIds.Contains(message.Id))
                .OrderBy(message => message.CreatedAt)
                .LastOrDefault();
            observedRunActivity |= session.State != OpenCodeSessionState.Ready
                || session.IsBusy
                || session.Messages.Count != initialMessageCount
                || latestAssistant is not null;

            if (frames.Count < maximumFrames && stopwatch.Elapsed >= nextCapture)
            {
                await CaptureFrameAsync(
                    frames.Count,
                    "running",
                    runRoot,
                    session,
                    control,
                    uiHost,
                    tokens,
                    frames,
                    diagnosticCollector,
                    cancellationToken);
                nextCapture = stopwatch.Elapsed + TimeSpan.FromMilliseconds(500);
            }

            if (observedRunActivity && session.State == OpenCodeSessionState.Ready && !session.IsBusy)
            {
                await CaptureFrameAsync(
                    frames.Count,
                    "terminal",
                    runRoot,
                    session,
                    control,
                    uiHost,
                    tokens,
                    frames,
                    diagnosticCollector,
                    cancellationToken);
                return latestAssistant;
            }

            await Task.Delay(100, cancellationToken);
        }
    }

    private static async Task CaptureFrameAsync(
        int sequence,
        string phase,
        string runRoot,
        IOpenCodeSession session,
        OpenCodeControl control,
        LiveSmokeUiHost uiHost,
        LiveSmokeDiagnosticTokenMap tokens,
        List<LiveSmokeFrameEvidence> frames,
        LiveSmokeDiagnosticCollector? diagnosticCollector,
        CancellationToken cancellationToken)
    {
        var fileName = $"frame-{sequence:0000}-{phase}.png";
        var render = await uiHost.CaptureAsync(Path.Combine(runRoot, fileName), cancellationToken);
        frames.Add(LiveSmokeDiagnostics.CreateFrameEvidence(sequence, phase, render, session, control, tokens));
        if (diagnosticCollector is not null)
        {
            await diagnosticCollector.CaptureAsync(control, session, cancellationToken);
        }
    }

    private static async Task<LiveSmokeDiagnosticEvidence?> TryCaptureDiagnosticsAsync(
        OpenCodeControl control,
        IOpenCodeSession? session,
        LiveSmokeDiagnosticCollector? diagnosticCollector)
    {
        if (session is null || diagnosticCollector is null)
        {
            return null;
        }

        try
        {
            await diagnosticCollector.CaptureAsync(control, session, CancellationToken.None);
            return diagnosticCollector.ToEvidence();
        }
        catch
        {
            return null;
        }
    }

    private static void PrintUsage(TextWriter writer)
    {
        writer.WriteLine("Usage: dotnet run --project tools/OpenCodeAvalonia.LiveSmoke -p:OpenCodeAvaloniaLiveSmokeEnsureSidecar=true -- --prompt <text> [options]");
        writer.WriteLine("Options:");
        writer.WriteLine("  --prompt <text>            Required; submitted once without expected-output validation");
        writer.WriteLine("  --workspace <path>         Default: /home/operator/source/repos/chat");
        writer.WriteLine("  --agent <name>             Default: build");
        writer.WriteLine("  --model <provider/model>   Default: openai/gpt-5.6-luna");
        writer.WriteLine("  --variant <name>           Default: low");
        writer.WriteLine("  --timeout-seconds <1..1800> Default: 180");
        writer.WriteLine("  --source-profile <path>    Default: ~/.local/state/opencodeavalonia/source-dev");
        writer.WriteLine("  --out <path>               Default: ./artifacts/live-smoke");
        writer.WriteLine("  --sidecar-root <path>      Optional exact selected custom sidecar root/executable");
    }
}

internal sealed record LiveSmokeSubmissionEvidence(
    bool Completed,
    bool ParentSubmitted,
    OpenCodeSessionState? TerminalState,
    string? ResponseText,
    bool? ExactResponseMetadata,
    IReadOnlyList<LiveSmokeFrameEvidence> Frames,
    LiveSmokeDiagnosticEvidence? Diagnostics,
    string? Error);

internal sealed record LiveSmokeEvidence(
    string RunId,
    DateTimeOffset StartedUtc,
    DateTimeOffset CompletedUtc,
    string Prompt,
    string Agent,
    string Model,
    string Variant,
    int ParentSubmissionCount,
    bool Completed,
    int CopiedConfigFileCount,
    bool AuthCopiedAndVerified,
    LiveSmokeSubmissionEvidence? Submission,
    string? Error);
