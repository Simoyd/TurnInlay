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
        var attempts = new List<LiveSmokeAttemptEvidence>();
        var parentSubmissionCount = 0;
        var success = false;
        var finalError = (string?)null;
        var startedUtc = DateTimeOffset.UtcNow;

        try
        {
            profile = LiveSmokeProfile.Prepare(options.SourceProfileRoot, runRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", "0");
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", options.SidecarRoot ?? AppContext.BaseDirectory);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", "1");
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_AUTOUPDATE", "1");

            Console.Error.WriteLine("Starting opt-in real-provider Avalonia.Headless Live Smoke.");
            using var headless = HeadlessUnitTestSession.StartNew(typeof(LiveSmokeApp), AvaloniaTestIsolationLevel.PerTest);
            var runResult = await headless.Dispatch(
                () => RunAttemptsAsync(options, profile, runRoot, attempts),
                CancellationToken.None);
            parentSubmissionCount = runResult.ParentSubmissionCount;
            success = runResult.Success;
            finalError = runResult.Error;
        }
        catch (Exception exception)
        {
            finalError = exception.Message;
        }

        var evidence = new LiveSmokeEvidence(
            runId,
            startedUtc,
            DateTimeOffset.UtcNow,
            options.Prompt,
            options.Agent,
            $"{options.ProviderId}/{options.ModelId}",
            options.Variant,
            options.MaxAttempts,
            parentSubmissionCount,
            success,
            profile?.ConfigFileCount ?? 0,
            profile is not null,
            attempts,
            success ? null : finalError ?? attempts.LastOrDefault()?.Error ?? "No attempt satisfied the Live Smoke proof.");
        await File.WriteAllTextAsync(
            Path.Combine(runRoot, "evidence.json"),
            JsonSerializer.Serialize(evidence, JsonOptions));

        Console.Error.WriteLine($"Live Smoke evidence: {runRoot}");
        if (!success)
        {
            Console.Error.WriteLine(evidence.Error);
            return 1;
        }

        Console.Error.WriteLine($"Live Smoke passed after {parentSubmissionCount} parent submission(s).");
        return 0;
    }

    private static async Task<LiveSmokeRunResult> RunAttemptsAsync(
        LiveSmokeOptions options,
        PreparedLiveSmokeProfile profile,
        string runRoot,
        List<LiveSmokeAttemptEvidence> attempts)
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
        var parentSubmissionCount = 0;
        var success = false;
        string? finalError = null;
        window.Show();

        try
        {
            for (var attemptNumber = 1; attemptNumber <= options.MaxAttempts; attemptNumber++)
            {
                using var attemptCts = new CancellationTokenSource(options.AttemptTimeout);
                IOpenCodeSession? session = null;
                var submitted = false;
                try
                {
                    Console.Error.WriteLine($"Attempt {attemptNumber}: initializing selected sidecar/runtime.");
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
                        attemptCts.Token);
                    Console.Error.WriteLine($"Attempt {attemptNumber}: verifying exact live catalog target.");
                    var selection = LiveSmokeValidation.RequireExactSelection(
                        session.Capabilities,
                        options.Agent,
                        options.ProviderId,
                        options.ModelId,
                        options.Variant);
                    uiHost.Attach(session);

                    var existingAssistantIds = session.Messages
                        .Where(message => message.Role == OpenCodeMessageRole.Assistant)
                        .Select(message => message.Id)
                        .ToHashSet(StringComparer.Ordinal);
                    parentSubmissionCount++;
                    submitted = true;
                    Console.Error.WriteLine($"Attempt {attemptNumber}: submitting parent prompt {parentSubmissionCount}/{options.MaxAttempts}.");
                    await ((IOpenCodePromptSubmissionSession)session).SubmitAsync(
                        new OpenCodePromptSubmission(options.Prompt, Array.Empty<OpenCodePromptAttachment>())
                        {
                            Agent = options.Agent,
                            Model = selection,
                            Variant = options.Variant,
                        },
                        attemptCts.Token);

                    var response = await WaitForTerminalAssistantAsync(
                        session,
                        existingAssistantIds,
                        attemptCts.Token);
                    var responseText = LiveSmokeValidation.ReadText(response);
                    var exactMetadata = LiveSmokeValidation.HasExactResponseMetadata(response, options.Agent, selection);
                    var containsPong = LiveSmokeValidation.IsPongResponse(responseText);
                    var screenshotPath = Path.Combine(runRoot, $"attempt-{attemptNumber}.png");
                    var renderProof = await uiHost.CaptureAsync(screenshotPath, responseText, attemptCts.Token);
                    var boundsPositive = renderProof.ControlWidth > 0
                        && renderProof.ControlHeight > 0
                        && renderProof.PixelWidth > 0
                        && renderProof.PixelHeight > 0;
                    success = exactMetadata && containsPong && renderProof.ResponseVisible && boundsPositive;
                    attempts.Add(new LiveSmokeAttemptEvidence(
                        attemptNumber,
                        true,
                        session.State,
                        responseText,
                        exactMetadata,
                        containsPong,
                        renderProof.ResponseVisible,
                        renderProof.ControlWidth,
                        renderProof.ControlHeight,
                        renderProof.PixelWidth,
                        renderProof.PixelHeight,
                        renderProof.ScreenshotFileName,
                        success ? null : "The terminal response did not satisfy every exact response/render proof."));

                    if (success)
                    {
                        Console.WriteLine(responseText);
                        break;
                    }
                }
                catch (Exception exception) when (exception is not OperationCanceledException || !attemptCts.IsCancellationRequested)
                {
                    attempts.Add(new LiveSmokeAttemptEvidence(
                        attemptNumber,
                        submitted,
                        session?.State,
                        null,
                        false,
                        false,
                        false,
                        null,
                        null,
                        null,
                        null,
                        null,
                        exception.Message));
                    finalError = exception.Message;
                    if (!submitted)
                    {
                        break;
                    }
                }
                catch (OperationCanceledException)
                {
                    var message = $"Attempt timed out after {options.AttemptTimeout.TotalSeconds:0} seconds.";
                    attempts.Add(new LiveSmokeAttemptEvidence(
                        attemptNumber,
                        submitted,
                        session?.State,
                        null,
                        false,
                        false,
                        false,
                        null,
                        null,
                        null,
                        null,
                        null,
                        message));
                    finalError = message;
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
                }
            }
        }
        finally
        {
            await uiHost.CloseAsync();
        }

        return new LiveSmokeRunResult(success, parentSubmissionCount, finalError);
    }

    private static async Task<OpenCodeMessage> WaitForTerminalAssistantAsync(
        IOpenCodeSession session,
        IReadOnlySet<string> existingAssistantIds,
        CancellationToken cancellationToken)
    {
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (session.State == OpenCodeSessionState.Faulted)
            {
                throw new InvalidOperationException(session.LastError ?? "The runtime entered a faulted state.");
            }

            var response = session.Messages
                .Where(message => message.Role == OpenCodeMessageRole.Assistant
                    && !existingAssistantIds.Contains(message.Id)
                    && !string.IsNullOrWhiteSpace(LiveSmokeValidation.ReadText(message)))
                .OrderBy(message => message.CreatedAt)
                .LastOrDefault();
            if (response is not null
                && session.State == OpenCodeSessionState.Ready
                && (response.Metadata.CompletedAt is not null || !string.IsNullOrWhiteSpace(response.Metadata.FinishReason)))
            {
                return response;
            }

            await Task.Delay(100, cancellationToken);
        }
    }

    private static void PrintUsage(TextWriter writer)
    {
        writer.WriteLine("Usage: dotnet run --project tools/OpenCodeAvalonia.LiveSmoke -p:OpenCodeAvaloniaLiveSmokeEnsureSidecar=true -- [options]");
        writer.WriteLine("Options:");
        writer.WriteLine("  --workspace <path>         Default: /home/operator/source/repos/chat");
        writer.WriteLine("  --prompt <text>            Default: Output pong");
        writer.WriteLine("  --agent <name>             Default: build");
        writer.WriteLine("  --model <provider/model>   Default: openai/gpt-5.6-luna");
        writer.WriteLine("  --variant <name>           Default: low");
        writer.WriteLine("  --attempts <1..5>          Default: 5 parent submissions maximum");
        writer.WriteLine("  --timeout-seconds <1..1800> Default: 180 per attempt");
        writer.WriteLine("  --source-profile <path>    Default: ~/.local/state/opencodeavalonia/source-dev");
        writer.WriteLine("  --out <path>               Default: ./artifacts/live-smoke");
        writer.WriteLine("  --sidecar-root <path>      Optional exact selected custom sidecar root/executable");
    }
}

internal sealed record LiveSmokeAttemptEvidence(
    int Attempt,
    bool ParentSubmitted,
    OpenCodeSessionState? TerminalState,
    string? ResponseText,
    bool ExactResponseMetadata,
    bool ResponseContainsPong,
    bool ResponseVisible,
    double? ControlWidth,
    double? ControlHeight,
    int? PixelWidth,
    int? PixelHeight,
    string? ScreenshotFileName,
    string? Error);

internal sealed record LiveSmokeEvidence(
    string RunId,
    DateTimeOffset StartedUtc,
    DateTimeOffset CompletedUtc,
    string Prompt,
    string Agent,
    string Model,
    string Variant,
    int MaximumParentAttempts,
    int ParentSubmissionCount,
    bool Success,
    int CopiedConfigFileCount,
    bool AuthCopiedAndVerified,
    IReadOnlyList<LiveSmokeAttemptEvidence> Attempts,
    string? Error);

internal sealed record LiveSmokeRunResult(
    bool Success,
    int ParentSubmissionCount,
    string? Error);
