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
    internal const string BackgroundSubagentsEnvironmentVariable = "OPENCODE_EXPERIMENTAL_BACKGROUND_SUBAGENTS";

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
        var stoppedOnGenericTask = submission?.StoppedOnGenericTask == true;
        var observationSucceeded = completed || stoppedOnGenericTask;
        var evidence = new LiveSmokeEvidence(
            runId,
            startedUtc,
            DateTimeOffset.UtcNow,
            options.Prompt,
            options.SetupPrompt,
            options.CompactAfterSetup,
            options.VerifyTranscriptRegions,
            options.VerifyRepeatedCompactionRegions,
            options.Agent,
            $"{options.ProviderId}/{options.ModelId}",
            options.Variant,
            options.VerifyRepeatedCompactionRegions && submission?.Completed == true
                ? 4
                : (submission?.SetupPromptSubmitted == true ? 1 : 0)
                  + (submission?.ParentSubmitted == true ? 1 : 0)
                  + (submission?.InactiveWorkspacePromptSubmitted == true ? 1 : 0),
            completed,
            stoppedOnGenericTask,
            options.DetachControlDuringTask,
            options.TaskRemountCycles,
            options.EnableBackgroundSubagents,
            options.InactiveWorkspacePrompt,
            profile?.ConfigFileCount ?? 0,
            profile is not null,
            submission,
            observationSucceeded ? null : finalError ?? "The Live Smoke observation did not complete.");
        await File.WriteAllTextAsync(
            Path.Combine(runRoot, "evidence.json"),
            JsonSerializer.Serialize(evidence, JsonOptions));

        Console.Error.WriteLine($"Live Smoke evidence: {runRoot}");
        if (!observationSucceeded)
        {
            Console.Error.WriteLine(evidence.Error);
            return 1;
        }

        Console.Error.WriteLine(stoppedOnGenericTask
            ? "Live Smoke stopped immediately after reproducing a completed generic Task row without an activity summary."
            : $"Live Smoke observation completed after {evidence.ParentSubmissionCount} parent submission(s).");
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
        };
        var uiHost = new LiveSmokeUiHost(window, control);
        var frames = new List<LiveSmokeFrameEvidence>();
        var tokens = new LiveSmokeDiagnosticTokenMap();
        LiveSmokeDiagnosticCollector? diagnosticCollector = null;
        IOpenCodeSession? session = null;
        IOpenCodeSession? idleSession = null;
        IOpenCodeServerProcess? dedicatedSidecar = null;
        var submitted = false;
        var setupSubmitted = false;
        var compactionCompleted = false;
        var inactiveWorkspaceSubmitted = false;
        var reproductionObserved = false;
        window.Show();

        try
        {
            using var timeoutCts = new CancellationTokenSource(options.Timeout);
            var cancellationToken = timeoutCts.Token;
            Console.Error.WriteLine("Initializing selected sidecar/runtime.");
            var runtimeStart = await StartRuntimeAsync(options, profile, runRoot, cancellationToken);
            session = runtimeStart.Session;
            dedicatedSidecar = runtimeStart.DedicatedSidecar;
            if (options.DetachControlDuringTask && !options.EnableBackgroundSubagents)
            {
                Console.Error.WriteLine("Starting a second normal runtime session for the alternate workspace control.");
                idleSession = await StartIdleRuntimeAsync(options, profile, cancellationToken);
                uiHost.AttachIdleWorkspace(idleSession);
            }

            Console.Error.WriteLine("Verifying exact live catalog target.");
            var selection = LiveSmokeValidation.RequireExactSelection(
                session.Capabilities,
                options.Agent,
                options.ProviderId,
                options.ModelId,
                options.Variant);
            var idleSelection = idleSession is null
                ? null
                : LiveSmokeValidation.RequireExactSelection(
                    idleSession.Capabilities,
                    options.Agent,
                    options.ProviderId,
                    options.ModelId,
                    options.Variant);
            uiHost.Attach(session);
            diagnosticCollector = new LiveSmokeDiagnosticCollector(tokens, DateTimeOffset.UtcNow);

            if (options.VerifyRepeatedCompactionRegions)
            {
                const string firstPostCompactionPrompt = "output pong";
                const string secondPostCompactionPrompt = "output pong again";

                async Task<OpenCodeMessage?> SubmitCompactionScenarioPromptAsync(string prompt, string frameLabel)
                {
                    await CaptureFrameAsync(frames.Count, $"before-{frameLabel}", runRoot, session, control, uiHost, tokens, frames, diagnosticCollector, false, cancellationToken);
                    var assistantIds = session.Messages
                        .Where(message => message.Role == OpenCodeMessageRole.Assistant)
                        .Select(message => message.Id)
                        .ToHashSet(StringComparer.Ordinal);
                    var messageCount = session.Messages.Count;
                    await SubmitPromptAsync(session, prompt, options, selection, cancellationToken);
                    var observation = await ObserveUntilTerminalAsync(
                        session,
                        control,
                        uiHost,
                        tokens,
                        assistantIds,
                        messageCount,
                        runRoot,
                        frames,
                        diagnosticCollector,
                        stopOnGenericTask: false,
                        detachControlDuringTask: false,
                        taskRemountCycles: 0,
                        cancellationToken);
                    await CaptureFrameAsync(frames.Count, $"after-{frameLabel}", runRoot, session, control, uiHost, tokens, frames, diagnosticCollector, false, cancellationToken);
                    return observation.LatestAssistant;
                }

                Console.Error.WriteLine("Submitting the first two turns for the first compacted region.");
                setupSubmitted = true;
                await SubmitCompactionScenarioPromptAsync(options.SetupPrompt!, "first-region-prompt-1");
                submitted = true;
                await SubmitCompactionScenarioPromptAsync(options.Prompt, "first-region-prompt-2");

                Console.Error.WriteLine("Creating and verifying the first complete multi-turn compacted region.");
                await CompactAndWaitForAuthoritativeCompletionAsync(session, cancellationToken);
                await uiHost.WaitForCompactionRegionCountAsync(1, cancellationToken);
                compactionCompleted = true;
                await CaptureFrameAsync(frames.Count, "first-compaction-collapsed", runRoot, session, control, uiHost, tokens, frames, diagnosticCollector, false, cancellationToken);
                await uiHost.ExpandCompactionRegionAsync(0, [options.SetupPrompt!, options.Prompt], cancellationToken);
                await CaptureFrameAsync(frames.Count, "first-compaction-expanded", runRoot, session, control, uiHost, tokens, frames, diagnosticCollector, false, cancellationToken);
                await uiHost.CollapseCompactionRegionAsync(0, cancellationToken);

                Console.Error.WriteLine("Submitting the two turns for the second compacted region.");
                await SubmitCompactionScenarioPromptAsync(firstPostCompactionPrompt, "second-region-prompt-1");
                var latestAssistant = await SubmitCompactionScenarioPromptAsync(secondPostCompactionPrompt, "second-region-prompt-2");

                Console.Error.WriteLine("Creating and independently verifying both compacted regions.");
                await CompactAndWaitForAuthoritativeCompletionAsync(session, cancellationToken);
                await uiHost.WaitForCompactionRegionCountAsync(2, cancellationToken);
                await CaptureFrameAsync(frames.Count, "second-compaction-collapsed", runRoot, session, control, uiHost, tokens, frames, diagnosticCollector, false, cancellationToken);
                await uiHost.ExpandCompactionRegionAsync(0, [options.SetupPrompt!, options.Prompt], cancellationToken);
                await CaptureFrameAsync(frames.Count, "first-compaction-reexpanded", runRoot, session, control, uiHost, tokens, frames, diagnosticCollector, false, cancellationToken);
                await uiHost.CollapseCompactionRegionAsync(0, cancellationToken);
                await uiHost.ExpandCompactionRegionAsync(
                    1,
                    [firstPostCompactionPrompt, secondPostCompactionPrompt],
                    cancellationToken,
                    verifyPrecedingSummaryParity: true);
                await CaptureFrameAsync(frames.Count, "second-compaction-expanded", runRoot, session, control, uiHost, tokens, frames, diagnosticCollector, false, cancellationToken);

                await diagnosticCollector.CaptureAsync(control, session, cancellationToken);
                var repeatedResponseText = latestAssistant is null ? null : LiveSmokeValidation.ReadText(latestAssistant);
                bool? repeatedExactMetadata = latestAssistant is null
                    ? null
                    : LiveSmokeValidation.HasExactResponseMetadata(latestAssistant, options.Agent, selection);
                return new LiveSmokeSubmissionEvidence(
                    true,
                    true,
                    false,
                    true,
                    true,
                    false,
                    false,
                    false,
                    uiHost.ControlSwitchCount,
                    session.State,
                    repeatedResponseText,
                    repeatedExactMetadata,
                    frames,
                    diagnosticCollector.ToEvidence(),
                    null);
            }

            if (options.SetupPrompt is not null)
            {
                await CaptureFrameAsync(frames.Count, "before-setup", runRoot, session, control, uiHost, tokens, frames, diagnosticCollector, false, cancellationToken);
                var setupAssistantIds = session.Messages
                    .Where(message => message.Role == OpenCodeMessageRole.Assistant)
                    .Select(message => message.Id)
                    .ToHashSet(StringComparer.Ordinal);
                var setupMessageCount = session.Messages.Count;
                Console.Error.WriteLine("Submitting one setup prompt before the corrected observation.");
                setupSubmitted = true;
                await SubmitPromptAsync(session, options.SetupPrompt, options, selection, cancellationToken);
                await ObserveUntilTerminalAsync(
                    session,
                    control,
                    uiHost,
                    tokens,
                    setupAssistantIds,
                    setupMessageCount,
                    runRoot,
                    frames,
                    diagnosticCollector,
                    stopOnGenericTask: false,
                    detachControlDuringTask: false,
                    taskRemountCycles: 0,
                    cancellationToken);

                if (options.VerifyTranscriptRegions)
                {
                    Console.Error.WriteLine("Expanding the completed Working region for mechanical and visual proof.");
                    await uiHost.ExpandFirstWorkingRegionAsync(cancellationToken);
                    await CaptureFrameAsync(frames.Count, "working-expanded", runRoot, session, control, uiHost, tokens, frames, diagnosticCollector, false, cancellationToken);
                }

                if (options.CompactAfterSetup)
                {
                    Console.Error.WriteLine("Compacting the target session after setup and before inactive-workspace observation.");
                    await CompactAndWaitForAuthoritativeCompletionAsync(session, cancellationToken);
                    await uiHost.WaitForCompactionRegionAsync(cancellationToken);
                    compactionCompleted = true;
                    await CaptureFrameAsync(frames.Count, "after-compaction", runRoot, session, control, uiHost, tokens, frames, diagnosticCollector, false, cancellationToken);
                }
            }

            await CaptureFrameAsync(frames.Count, "before-submit", runRoot, session, control, uiHost, tokens, frames, diagnosticCollector, false, cancellationToken);
            var existingAssistantIds = session.Messages
                .Where(message => message.Role == OpenCodeMessageRole.Assistant)
                .Select(message => message.Id)
                .ToHashSet(StringComparer.Ordinal);
            var initialMessageCount = session.Messages.Count;

            submitted = true;
            Console.Error.WriteLine("Submitting one parent prompt for observation.");
            await SubmitPromptAsync(session, options.Prompt, options, selection, cancellationToken);
            if (idleSession is not null && idleSelection is not null && options.InactiveWorkspacePrompt is not null)
            {
                Console.Error.WriteLine("Submitting one authorized prompt to the alternate workspace session.");
                inactiveWorkspaceSubmitted = true;
                await ((IOpenCodePromptSubmissionSession)idleSession).SubmitAsync(
                    new OpenCodePromptSubmission(options.InactiveWorkspacePrompt, Array.Empty<OpenCodePromptAttachment>())
                    {
                        Agent = options.Agent,
                        Model = idleSelection,
                        Variant = options.Variant,
                    },
                    cancellationToken);
            }

            var observation = await ObserveUntilTerminalAsync(
                session,
                control,
                uiHost,
                tokens,
                existingAssistantIds,
                initialMessageCount,
                runRoot,
                frames,
                diagnosticCollector,
                options.StopOnGenericTask,
                options.DetachControlDuringTask,
                options.TaskRemountCycles,
                cancellationToken);
            if (observation.StoppedOnGenericTask)
            {
                reproductionObserved = true;
                return new LiveSmokeSubmissionEvidence(
                    false,
                    true,
                    true,
                    setupSubmitted,
                    compactionCompleted,
                    uiHost.DetachedDuringTask,
                    idleSession is not null,
                    inactiveWorkspaceSubmitted,
                    uiHost.ControlSwitchCount,
                    session.State,
                    null,
                    null,
                    frames,
                    diagnosticCollector.ToEvidence(),
                    null);
            }

            var response = observation.LatestAssistant;
            var responseText = response is null ? null : LiveSmokeValidation.ReadText(response);
            bool? exactMetadata = response is null
                ? null
                : LiveSmokeValidation.HasExactResponseMetadata(response, options.Agent, selection);
            if (options.VerifyTranscriptRegions)
            {
                await CaptureFrameAsync(frames.Count, "regions-collapsed", runRoot, session, control, uiHost, tokens, frames, diagnosticCollector, false, cancellationToken);
                Console.Error.WriteLine("Expanding the descriptor-backed Compacted region for recall proof.");
                await uiHost.ExpandFirstCompactionRegionAsync(cancellationToken);
                Console.Error.WriteLine("Expanding nested Working and tool details inside the Compacted region.");
                await uiHost.ExpandFirstCompactionWorkingAndToolDetailsAsync(cancellationToken);
                await CaptureFrameAsync(frames.Count, "compaction-expanded", runRoot, session, control, uiHost, tokens, frames, diagnosticCollector, false, cancellationToken);
            }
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
                false,
                setupSubmitted,
                compactionCompleted,
                uiHost.DetachedDuringTask,
                idleSession is not null,
                inactiveWorkspaceSubmitted,
                uiHost.ControlSwitchCount,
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
                false,
                setupSubmitted,
                compactionCompleted,
                uiHost.DetachedDuringTask,
                idleSession is not null,
                inactiveWorkspaceSubmitted,
                uiHost.ControlSwitchCount,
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
                false,
                setupSubmitted,
                compactionCompleted,
                uiHost.DetachedDuringTask,
                idleSession is not null,
                inactiveWorkspaceSubmitted,
                uiHost.ControlSwitchCount,
                session?.State,
                null,
                null,
                frames,
                await TryCaptureDiagnosticsAsync(control, session, diagnosticCollector),
                exception.Message);
        }
        finally
        {
            if (reproductionObserved)
            {
                var cleanupFailures = await LiveSmokeReproductionStop.CleanupAsync(
                    dedicatedSidecar is null ? null : () => dedicatedSidecar.DisposeAsync().AsTask(),
                    () => uiHost.ResetAsync(CancellationToken.None),
                    session is null && idleSession is null
                        ? static () => Task.CompletedTask
                        : () => DisposeSessionsAsync(session, idleSession),
                    uiHost.CloseAsync);
                if (cleanupFailures.Count > 0)
                {
                    Console.Error.WriteLine($"Live Smoke retained the reproduction after {cleanupFailures.Count} bounded cleanup step(s) failed or timed out.");
                }
            }
            else
            {
                try
                {
                    if (session is not null)
                    {
                        try
                        {
                            await uiHost.ResetAsync(CancellationToken.None);
                        }
                        finally
                        {
                            await DisposeSessionsAsync(session, idleSession);
                        }
                    }
                }
                finally
                {
                    try
                    {
                        if (dedicatedSidecar is not null)
                        {
                            await dedicatedSidecar.DisposeAsync();
                        }
                    }
                    finally
                    {
                        await uiHost.CloseAsync();
                    }
                }
            }
        }
    }

    private static async Task<LiveSmokeRuntimeStart> StartRuntimeAsync(
        LiveSmokeOptions options,
        PreparedLiveSmokeProfile profile,
        string runRoot,
        CancellationToken cancellationToken)
    {
        var configuration = CreateRuntimeConfiguration(options, "OpenCodeAvalonia Live Smoke");
        if (!options.EnableBackgroundSubagents)
        {
            var session = await OpenCodeRuntime.StartSessionAsync(
                configuration,
                profile.RuntimeStorageRoot,
                OpenCodePersistenceOptions.Disabled,
                cancellationToken);
            return new LiveSmokeRuntimeStart(session, null);
        }

        Console.Error.WriteLine("Starting a dedicated authenticated selected sidecar with background subagents enabled.");
        var launch = await OpenCodeServerProcess.CreateLaunchAsync(
            new OpenCodeSidecarLeaseRequest(
                options.WorkspacePath,
                "127.0.0.1",
                0,
                PureMode: false,
                StreamDiagnosticsEnabled: true,
                StreamDiagnosticsSchemaMarker: OpenCodeRuntimeStreamDiagnostics.SchemaMarker,
                SidecarEnvironmentRoot: Path.Combine(profile.EnvironmentRoot, "sidecar-state")),
            cancellationToken);
        EnableBackgroundSubagents(launch.StartInfo);
        var sidecar = await OpenCodeServerProcess.StartAsync(launch, cancellationToken);
        OpenCodeRuntimeSession? runtime = null;
        try
        {
            var credentials = launch.Credentials
                ?? throw new InvalidOperationException("The selected dedicated sidecar launch did not provide generated credentials.");
            var leaseProvider = new LiveSmokeDedicatedSidecarLeaseProvider(
                sidecar.Endpoint,
                credentials,
                launch.Provenance,
                () => sidecar.IsRunning);
            runtime = new OpenCodeRuntimeSession(
                configuration,
                httpClient: null,
                profile.RuntimeStorageRoot,
                OpenCodePersistenceOptions.Disabled,
                sidecarLeaseProvider: leaseProvider);
            await runtime.InitializeAsync(cancellationToken);
            return new LiveSmokeRuntimeStart(runtime, sidecar);
        }
        catch
        {
            try
            {
                if (runtime is not null)
                {
                    await runtime.DisposeAsync();
                }
            }
            finally
            {
                await sidecar.DisposeAsync();
            }

            throw;
        }
    }

    private static Task SubmitPromptAsync(
        IOpenCodeSession session,
        string prompt,
        LiveSmokeOptions options,
        OpenCodeModelSelection selection,
        CancellationToken cancellationToken)
    {
        var submission = new OpenCodePromptSubmission(prompt, Array.Empty<OpenCodePromptAttachment>())
        {
            Agent = options.Agent,
            Model = selection,
            Variant = options.Variant,
        };
        return session is IOpenCodeActiveRunPromptSession activeRunPromptSession
               && activeRunPromptSession.CanSubmitActiveRunPrompt
               && session.State is OpenCodeSessionState.Running or OpenCodeSessionState.WaitingForTool
            ? activeRunPromptSession.SubmitActiveRunPromptAsync(submission, cancellationToken)
            : ((IOpenCodePromptSubmissionSession)session).SubmitAsync(submission, cancellationToken);
    }

    private static async Task CompactAndWaitForAuthoritativeCompletionAsync(
        IOpenCodeSession session,
        CancellationToken cancellationToken)
    {
        var baseline = new LiveSmokeCompactionBaseline(
            GetCompactionMarkerIds(session),
            GetCompactionRegionIds(session));
        await LiveSmokeCompactionCompletion.WaitAsync(
            baseline,
            () => new LiveSmokeCompactionSnapshot(
                session.State,
                session.IsBusy,
                GetCompactionMarkerIds(session),
                GetCompactionRegionIds(session),
                session.LastError),
            cancellationToken => ((IOpenCodeRuntimeActionSession)session).ExecuteRuntimeActionAsync(
                OpenCodeRuntimeActionKind.Compact,
                cancellationToken),
            handler => session.Changed += handler,
            handler => session.Changed -= handler,
            cancellationToken);
    }

    internal sealed record LiveSmokeCompactionBaseline(
        IReadOnlySet<string> MarkerIds,
        IReadOnlySet<string> RegionIds);

    internal sealed record LiveSmokeCompactionObservation(
        bool ObservedMarker,
        bool ObservedRegion,
        bool ObservedRunActivity,
        bool IsComplete)
    {
        internal static LiveSmokeCompactionObservation Empty { get; } = new(false, false, false, false);
    }

    internal sealed record LiveSmokeCompactionSnapshot(
        OpenCodeSessionState State,
        bool IsBusy,
        IReadOnlySet<string> MarkerIds,
        IReadOnlySet<string> RegionIds,
        string? LastError);

    internal static class LiveSmokeCompactionCompletion
    {
        internal static async Task WaitAsync(
            LiveSmokeCompactionBaseline baseline,
            Func<LiveSmokeCompactionSnapshot> snapshot,
            Func<CancellationToken, Task> start,
            Action<EventHandler<OpenCodeSessionChangedEventArgs>> subscribe,
            Action<EventHandler<OpenCodeSessionChangedEventArgs>> unsubscribe,
            CancellationToken cancellationToken)
        {
            var changed = NewSignal();
            EventHandler<OpenCodeSessionChangedEventArgs> handler = (_, _) =>
                Volatile.Read(ref changed).TrySetResult(true);
            subscribe(handler);
            try
            {
                await start(cancellationToken);
                var observation = LiveSmokeCompactionObservation.Empty;
                while (true)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var current = snapshot();
                    observation = Observe(
                        baseline,
                        observation,
                        current.State,
                        current.IsBusy,
                        current.MarkerIds,
                        current.RegionIds,
                        current.LastError);
                    if (observation.IsComplete)
                    {
                        return;
                    }

                    var observed = Volatile.Read(ref changed);
                    await observed.Task.WaitAsync(cancellationToken);
                    Interlocked.CompareExchange(ref changed, NewSignal(), observed);
                }
            }
            finally
            {
                unsubscribe(handler);
            }
        }

        private static TaskCompletionSource<bool> NewSignal()
        {
            return new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        internal static LiveSmokeCompactionObservation Observe(
            LiveSmokeCompactionBaseline baseline,
            LiveSmokeCompactionObservation previous,
            OpenCodeSessionState state,
            bool isBusy,
            IReadOnlySet<string> markerIds,
            IReadOnlySet<string> regionIds,
            string? lastError)
        {
            if (state == OpenCodeSessionState.Faulted)
            {
                throw new InvalidOperationException(lastError ?? "The runtime faulted while waiting for manual compaction to settle.");
            }

            var observedMarker = previous.ObservedMarker || markerIds.Any(id => !baseline.MarkerIds.Contains(id));
            var observedRegion = previous.ObservedRegion || regionIds.Any(id => !baseline.RegionIds.Contains(id));
            var observedRunActivity = previous.ObservedRunActivity || state != OpenCodeSessionState.Ready || isBusy;
            var complete = state == OpenCodeSessionState.Ready
                && !isBusy
                && (observedRegion || (observedMarker && observedRunActivity));
            return new LiveSmokeCompactionObservation(observedMarker, observedRegion, observedRunActivity, complete);
        }
    }

    private static IReadOnlySet<string> GetCompactionMarkerIds(IOpenCodeSession session)
    {
        return session.Messages
            .Where(static message => message.Parts.OfType<OpenCodeCompactionMessagePart>().Any())
            .Select(static message => message.Id)
            .ToHashSet(StringComparer.Ordinal);
    }

    private static IReadOnlySet<string> GetCompactionRegionIds(IOpenCodeSession session)
    {
        return session is IOpenCodeTranscriptHistorySession history
            ? history.TranscriptBaseline.Regions
                .Select(static region => $"{region.MarkerId}\n{region.SummaryMessageId}")
                .ToHashSet(StringComparer.Ordinal)
            : new HashSet<string>(StringComparer.Ordinal);
    }

    private static Task<IOpenCodeSession> StartIdleRuntimeAsync(
        LiveSmokeOptions options,
        PreparedLiveSmokeProfile profile,
        CancellationToken cancellationToken)
    {
        return OpenCodeRuntime.StartSessionAsync(
            CreateRuntimeConfiguration(options, "OpenCodeAvalonia Live Smoke Idle Workspace"),
            profile.RuntimeStorageRoot,
            OpenCodePersistenceOptions.Disabled,
            cancellationToken);
    }

    private static OpenCodeRuntimeConfiguration CreateRuntimeConfiguration(
        LiveSmokeOptions options,
        string sessionTitle)
    {
        return new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = options.WorkspacePath,
            CreateSessionOnStart = true,
            RestoreLatestAutosaveOnStart = false,
            SessionTitle = sessionTitle,
            PreferredAgent = options.Agent,
            PreferredModel = new OpenCodeModelSelection(options.ProviderId, options.ModelId, options.Variant),
        };
    }

    private static async Task DisposeSessionsAsync(IOpenCodeSession? targetSession, IOpenCodeSession? idleSession)
    {
        try
        {
            if (targetSession is not null)
            {
                await targetSession.DisposeAsync();
            }
        }
        finally
        {
            if (idleSession is not null)
            {
                await idleSession.DisposeAsync();
            }
        }
    }

    internal static void EnableBackgroundSubagents(System.Diagnostics.ProcessStartInfo startInfo)
    {
        ArgumentNullException.ThrowIfNull(startInfo);
        startInfo.Environment[BackgroundSubagentsEnvironmentVariable] = "true";
    }

    private static async Task<LiveSmokeObservationResult> ObserveUntilTerminalAsync(
        IOpenCodeSession session,
        OpenCodeControl control,
        LiveSmokeUiHost uiHost,
        LiveSmokeDiagnosticTokenMap tokens,
        IReadOnlySet<string> existingAssistantIds,
        int initialMessageCount,
        string runRoot,
        List<LiveSmokeFrameEvidence> frames,
        LiveSmokeDiagnosticCollector diagnosticCollector,
        bool stopOnGenericTask,
        bool detachControlDuringTask,
        int taskRemountCycles,
        CancellationToken cancellationToken)
    {
        const int maximumFrames = 600;
        var stopwatch = Stopwatch.StartNew();
        var nextCapture = TimeSpan.Zero;
        var observedRunActivity = false;
        OpenCodeMessage? latestAssistant = null;
        OpenCodeSessionBoundTaskKey? detachedTaskKey = null;
        var remainingRemountCycles = taskRemountCycles;
        var nextControlSwitch = TimeSpan.MaxValue;
        var detachProbeFinished = false;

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

            if (detachControlDuringTask && !uiHost.DetachedDuringTask)
            {
                var activeTask = control.SessionBoundTasks.FirstOrDefault(static task => task.IsActive);
                if (activeTask is not null)
                {
                    detachedTaskKey = activeTask.TaskKey;
                    Console.Error.WriteLine("Switching to the inactive workspace while the target control's exact foreground Task is active.");
                    await uiHost.ShowInactiveWorkspaceAsync(cancellationToken);
                    nextControlSwitch = stopwatch.Elapsed + TimeSpan.FromMilliseconds(200);
                    continue;
                }
            }

            if (detachedTaskKey is not null && !detachProbeFinished)
            {
                var parentFinished = observedRunActivity && session.State == OpenCodeSessionState.Ready && !session.IsBusy;
                if (parentFinished)
                {
                    detachProbeFinished = true;
                    Console.Error.WriteLine("Recreating the target pane host and hydrating the same control after the inactive parent turn finished.");
                    await uiHost.ShowTargetWorkspaceAsync(cancellationToken);
                    var remountedFrame = await CaptureFrameAsync(
                        frames.Count,
                        "remounted",
                        runRoot,
                        session,
                        control,
                        uiHost,
                        tokens,
                        frames,
                        diagnosticCollector,
                        stopOnGenericTask,
                        cancellationToken);
                    if (stopOnGenericTask && remountedFrame.CompletedGenericTaskWithoutActivitySummary)
                    {
                        await StopAfterGenericTaskReproductionAsync(session, cancellationToken);
                        return new LiveSmokeObservationResult(latestAssistant, true);
                    }

                    nextCapture = stopwatch.Elapsed + TimeSpan.FromMilliseconds(500);
                }
                else if (stopwatch.Elapsed >= nextControlSwitch && remainingRemountCycles > 0)
                {
                    if (uiHost.IsTargetControlMounted)
                    {
                        await uiHost.ShowInactiveWorkspaceAsync(cancellationToken);
                    }
                    else
                    {
                        await uiHost.ShowTargetWorkspaceAsync(cancellationToken);
                        remainingRemountCycles--;
                    }

                    nextControlSwitch = stopwatch.Elapsed + TimeSpan.FromMilliseconds(200);
                }
                else if (stopwatch.Elapsed >= nextControlSwitch
                    && remainingRemountCycles == 0
                    && uiHost.IsTargetControlMounted)
                {
                    await uiHost.ShowInactiveWorkspaceAsync(cancellationToken);
                }

                if (!detachProbeFinished && !uiHost.IsTargetControlMounted)
                {
                    await Task.Delay(100, cancellationToken);
                    continue;
                }
            }

            if (frames.Count < maximumFrames && stopwatch.Elapsed >= nextCapture)
            {
                var frame = await CaptureFrameAsync(
                    frames.Count,
                    "running",
                    runRoot,
                    session,
                    control,
                    uiHost,
                    tokens,
                    frames,
                    diagnosticCollector,
                    stopOnGenericTask,
                    cancellationToken);
                if (stopOnGenericTask && frame.CompletedGenericTaskWithoutActivitySummary)
                {
                    await StopAfterGenericTaskReproductionAsync(session, cancellationToken);
                    return new LiveSmokeObservationResult(latestAssistant, true);
                }

                nextCapture = stopwatch.Elapsed + TimeSpan.FromMilliseconds(500);
            }

            if (observedRunActivity && session.State == OpenCodeSessionState.Ready && !session.IsBusy)
            {
                var frame = await CaptureFrameAsync(
                    frames.Count,
                    "terminal",
                    runRoot,
                    session,
                    control,
                    uiHost,
                    tokens,
                    frames,
                    diagnosticCollector,
                    stopOnGenericTask,
                    cancellationToken);
                return new LiveSmokeObservationResult(
                    latestAssistant,
                    stopOnGenericTask && frame.CompletedGenericTaskWithoutActivitySummary);
            }

            await Task.Delay(100, cancellationToken);
        }
    }

    private static async Task<LiveSmokeFrameEvidence> CaptureFrameAsync(
        int sequence,
        string phase,
        string runRoot,
        IOpenCodeSession session,
        OpenCodeControl control,
        LiveSmokeUiHost uiHost,
        LiveSmokeDiagnosticTokenMap tokens,
        List<LiveSmokeFrameEvidence> frames,
        LiveSmokeDiagnosticCollector? diagnosticCollector,
        bool stopOnGenericTask,
        CancellationToken cancellationToken)
    {
        var fileName = $"frame-{sequence:0000}-{phase}.png";
        var render = await uiHost.CaptureAsync(Path.Combine(runRoot, fileName), cancellationToken);
        var frame = LiveSmokeDiagnostics.CreateFrameEvidence(sequence, phase, render, session, control, tokens);
        frames.Add(frame);
        if (diagnosticCollector is not null
            && !(stopOnGenericTask && frame.CompletedGenericTaskWithoutActivitySummary))
        {
            await diagnosticCollector.CaptureAsync(control, session, cancellationToken);
        }

        return frame;
    }

    private static async Task StopAfterGenericTaskReproductionAsync(
        IOpenCodeSession session,
        CancellationToken cancellationToken)
    {
        Console.Error.WriteLine("Completed generic Task row without an activity summary reproduced; stopping the active run now.");
        if (!session.CanCancel)
        {
            return;
        }

        if (!await LiveSmokeReproductionStop.TryAbortAsync(session.CancelAsync, cancellationToken))
        {
            Console.Error.WriteLine("The bounded cancellation request failed or timed out; terminating the dedicated process next.");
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
        writer.WriteLine("  --stop-on-generic-task     Stop when a completed generic Task row has no activity summary");
        writer.WriteLine("  --detach-control-during-task Emulate inactive SampleHost workspace until the parent turn finishes");
        writer.WriteLine("  --task-remount-cycles <0..20> Extra SampleHost-style workspace cycles while that Task is active");
        writer.WriteLine("  --inactive-workspace-prompt <text> Optional one-time prompt for the alternate live workspace session");
        writer.WriteLine("  --setup-prompt <text>      Optional one-time target-session setup prompt before observation");
        writer.WriteLine("  --compact-after-setup      Compact the target session after the setup prompt completes");
        writer.WriteLine("  --verify-transcript-regions Expand and capture Working/Compacted regions; requires compact setup mode");
        writer.WriteLine("  --verify-repeated-compaction-regions Submit four turns, compact twice, and verify both complete regions; requires --setup-prompt");
        writer.WriteLine("  --enable-background-subagents Use a dedicated authenticated sidecar with the experimental flag");
        writer.WriteLine("  --source-profile <path>    Default: ~/.local/state/opencodeavalonia/source-dev");
        writer.WriteLine("  --out <path>               Default: ./artifacts/live-smoke");
        writer.WriteLine("  --sidecar-root <path>      Optional exact selected custom sidecar root/executable");
    }
}

internal sealed record LiveSmokeSubmissionEvidence(
    bool Completed,
    bool ParentSubmitted,
    bool StoppedOnGenericTask,
    bool SetupPromptSubmitted,
    bool CompactionCompleted,
    bool DetachedControlDuringTask,
    bool InactiveWorkspaceSessionAttached,
    bool InactiveWorkspacePromptSubmitted,
    int ControlSwitchCount,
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
    string? SetupPrompt,
    bool CompactAfterSetupRequested,
    bool VerifyTranscriptRegionsRequested,
    bool VerifyRepeatedCompactionRegionsRequested,
    string Agent,
    string Model,
    string Variant,
    int ParentSubmissionCount,
    bool Completed,
    bool StoppedOnGenericTask,
    bool DetachControlDuringTaskRequested,
    int TaskRemountCyclesRequested,
    bool EnableBackgroundSubagentsRequested,
    string? InactiveWorkspacePrompt,
    int CopiedConfigFileCount,
    bool AuthCopiedAndVerified,
    LiveSmokeSubmissionEvidence? Submission,
    string? Error);

internal sealed record LiveSmokeObservationResult(
    OpenCodeMessage? LatestAssistant,
    bool StoppedOnGenericTask);

internal sealed record LiveSmokeRuntimeStart(
    IOpenCodeSession Session,
    IOpenCodeServerProcess? DedicatedSidecar);
