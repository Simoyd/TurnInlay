using System.Diagnostics.CodeAnalysis;

namespace TurnInlay.LiveSmoke;

internal sealed record LiveSmokeOptions(
    bool ShowHelp,
    string WorkspacePath,
    string Prompt,
    string? InactiveWorkspacePrompt,
    string? SetupPrompt,
    bool CompactAfterSetup,
    bool VerifyTranscriptRegions,
    bool VerifyRepeatedCompactionRegions,
    string Agent,
    string ProviderId,
    string ModelId,
    string Variant,
    TimeSpan Timeout,
    bool StopOnGenericTask,
    bool DetachControlDuringTask,
    int TaskRemountCycles,
    bool EnableBackgroundSubagents,
    string SourceProfileRoot,
    string OutputRoot,
    string? SidecarRoot)
{
    internal static bool TryParse(
        IReadOnlyList<string> args,
        [NotNullWhen(true)] out LiveSmokeOptions? options,
        [NotNullWhen(false)] out string? error)
    {
        options = null;
        error = null;

        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        var stopOnGenericTask = false;
        var detachControlDuringTask = false;
        var enableBackgroundSubagents = false;
        var compactAfterSetup = false;
        var verifyTranscriptRegions = false;
        var verifyRepeatedCompactionRegions = false;
        for (var index = 0; index < args.Count; index++)
        {
            var argument = args[index];
            if (argument is "-h" or "--help" or "/?")
            {
                options = CreateDefaults(showHelp: true);
                return true;
            }

            if (argument == "--stop-on-generic-task")
            {
                if (stopOnGenericTask)
                {
                    error = "--stop-on-generic-task may be supplied only once.";
                    return false;
                }

                stopOnGenericTask = true;
                continue;
            }

            if (argument == "--enable-background-subagents")
            {
                if (enableBackgroundSubagents)
                {
                    error = "--enable-background-subagents may be supplied only once.";
                    return false;
                }

                enableBackgroundSubagents = true;
                continue;
            }

            if (argument == "--detach-control-during-task")
            {
                if (detachControlDuringTask)
                {
                    error = "--detach-control-during-task may be supplied only once.";
                    return false;
                }

                detachControlDuringTask = true;
                continue;
            }

            if (argument == "--compact-after-setup")
            {
                if (compactAfterSetup)
                {
                    error = "--compact-after-setup may be supplied only once.";
                    return false;
                }

                compactAfterSetup = true;
                continue;
            }

            if (argument == "--verify-transcript-regions")
            {
                if (verifyTranscriptRegions)
                {
                    error = "--verify-transcript-regions may be supplied only once.";
                    return false;
                }

                verifyTranscriptRegions = true;
                continue;
            }

            if (argument == "--verify-repeated-compaction-regions")
            {
                if (verifyRepeatedCompactionRegions)
                {
                    error = "--verify-repeated-compaction-regions may be supplied only once.";
                    return false;
                }

                verifyRepeatedCompactionRegions = true;
                continue;
            }

            if (!KnownOptions.Contains(argument))
            {
                error = $"Unknown option '{argument}'.";
                return false;
            }

            if (index + 1 >= args.Count || args[index + 1].StartsWith("--", StringComparison.Ordinal))
            {
                error = $"{argument} requires a value.";
                return false;
            }

            if (!values.TryAdd(argument, args[++index]))
            {
                error = $"{argument} may be supplied only once.";
                return false;
            }
        }

        var defaults = CreateDefaults(showHelp: false);
        var workspace = Read(values, "--workspace", defaults.WorkspacePath);
        if (!values.TryGetValue("--prompt", out var prompt) || string.IsNullOrWhiteSpace(prompt))
        {
            error = "--prompt is required and must be non-empty.";
            return false;
        }

        var agent = Read(values, "--agent", defaults.Agent);
        var model = Read(values, "--model", $"{defaults.ProviderId}/{defaults.ModelId}");
        var variant = Read(values, "--variant", defaults.Variant);
        var sourceProfile = Read(values, "--source-profile", defaults.SourceProfileRoot);
        var outputRoot = Read(values, "--out", defaults.OutputRoot);
        var sidecarRoot = ReadOptional(values, "--sidecar-root");
        var inactiveWorkspacePrompt = ReadOptional(values, "--inactive-workspace-prompt");
        var setupPrompt = ReadOptional(values, "--setup-prompt");

        if (string.IsNullOrWhiteSpace(workspace)
            || string.IsNullOrWhiteSpace(agent)
            || string.IsNullOrWhiteSpace(variant)
            || string.IsNullOrWhiteSpace(sourceProfile)
            || string.IsNullOrWhiteSpace(outputRoot))
        {
            error = "Workspace, prompt, agent, variant, source profile, and output root must be non-empty.";
            return false;
        }

        foreach (var name in new[] { "--source-profile", "--out", "--workspace", "--sidecar-root" })
        {
            if (values.TryGetValue(name, out var path) && (path.Length == 0 || path != path.Trim()))
            {
                error = $"{name} requires a path without surrounding whitespace.";
                return false;
            }
        }

        var separator = model.IndexOf('/');
        if (separator <= 0 || separator == model.Length - 1 || model.IndexOf('/', separator + 1) >= 0)
        {
            error = "--model must use the exact provider/model form.";
            return false;
        }

        if (!TryReadBoundedInt(values, "--timeout-seconds", (int)defaults.Timeout.TotalSeconds, 1, 1800, out var timeoutSeconds, out error))
        {
            error ??= "A bounded numeric option was invalid.";
            return false;
        }

        if (!TryReadBoundedInt(values, "--task-remount-cycles", defaults.TaskRemountCycles, 0, 20, out var taskRemountCycles, out error))
        {
            error ??= "A bounded numeric option was invalid.";
            return false;
        }

        if (taskRemountCycles > 0 && !detachControlDuringTask)
        {
            error = "--task-remount-cycles requires --detach-control-during-task.";
            return false;
        }

        if (!string.IsNullOrWhiteSpace(inactiveWorkspacePrompt) && !detachControlDuringTask)
        {
            error = "--inactive-workspace-prompt requires --detach-control-during-task.";
            return false;
        }

        if (compactAfterSetup && string.IsNullOrWhiteSpace(setupPrompt))
        {
            error = "--compact-after-setup requires --setup-prompt.";
            return false;
        }

        if (verifyTranscriptRegions && !compactAfterSetup)
        {
            error = "--verify-transcript-regions requires --compact-after-setup.";
            return false;
        }

        if (verifyRepeatedCompactionRegions && string.IsNullOrWhiteSpace(setupPrompt))
        {
            error = "--verify-repeated-compaction-regions requires --setup-prompt.";
            return false;
        }

        if (verifyRepeatedCompactionRegions
            && (compactAfterSetup
                || verifyTranscriptRegions
                || stopOnGenericTask
                || detachControlDuringTask
                || !string.IsNullOrWhiteSpace(inactiveWorkspacePrompt)))
        {
            error = "--verify-repeated-compaction-regions cannot be combined with compact-setup, generic-task-stop, detach, or inactive-workspace modes.";
            return false;
        }

        options = new LiveSmokeOptions(
            false,
            Path.GetFullPath(workspace),
            prompt.Trim(),
            string.IsNullOrWhiteSpace(inactiveWorkspacePrompt) ? null : inactiveWorkspacePrompt.Trim(),
            string.IsNullOrWhiteSpace(setupPrompt) ? null : setupPrompt.Trim(),
            compactAfterSetup,
            verifyTranscriptRegions,
            verifyRepeatedCompactionRegions,
            agent.Trim(),
            model[..separator].Trim(),
            model[(separator + 1)..].Trim(),
            variant.Trim(),
            TimeSpan.FromSeconds(timeoutSeconds),
            stopOnGenericTask,
            detachControlDuringTask,
            taskRemountCycles,
            enableBackgroundSubagents,
            Path.GetFullPath(sourceProfile),
            Path.GetFullPath(outputRoot),
            sidecarRoot is null ? null : Path.GetFullPath(sidecarRoot));
        return true;
    }

    private static readonly HashSet<string> KnownOptions = new(StringComparer.Ordinal)
    {
        "--workspace",
        "--prompt",
        "--agent",
        "--model",
        "--variant",
        "--timeout-seconds",
        "--task-remount-cycles",
        "--inactive-workspace-prompt",
        "--setup-prompt",
        "--source-profile",
        "--out",
        "--sidecar-root",
    };

    private static LiveSmokeOptions CreateDefaults(bool showHelp)
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return new LiveSmokeOptions(
            showHelp,
            "/home/operator/source/repos/chat",
            string.Empty,
            null,
            null,
            false,
            false,
            false,
            "build",
            "openai",
            "gpt-5.6-luna",
            "low",
            TimeSpan.FromMinutes(3),
            false,
            false,
            0,
            false,
            Path.Combine(home, ".local", "state", "turninlay", "source-dev"),
            Path.Combine(Environment.CurrentDirectory, "artifacts", "live-smoke"),
            null);
    }

    private static string Read(IReadOnlyDictionary<string, string> values, string name, string defaultValue)
    {
        return values.TryGetValue(name, out var value) ? value : defaultValue;
    }

    private static string? ReadOptional(IReadOnlyDictionary<string, string> values, string name)
    {
        return values.TryGetValue(name, out var value) ? value : null;
    }

    private static bool TryReadBoundedInt(
        IReadOnlyDictionary<string, string> values,
        string name,
        int defaultValue,
        int minimum,
        int maximum,
        out int result,
        out string? error)
    {
        result = defaultValue;
        error = null;
        if (!values.TryGetValue(name, out var value))
        {
            return true;
        }

        if (!int.TryParse(value, out result) || result < minimum || result > maximum)
        {
            error = $"{name} must be an integer from {minimum} through {maximum}.";
            return false;
        }

        return true;
    }
}
