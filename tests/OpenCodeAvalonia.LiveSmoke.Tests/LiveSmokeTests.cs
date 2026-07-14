using OpenCodeAvalonia.Core;
using Xunit;

namespace OpenCodeAvalonia.LiveSmoke.Tests;

public sealed class LiveSmokeTests
{
    [Fact]
    public void DefaultsPinRequestedRunTargetAndFiveAttemptCeiling()
    {
        Assert.True(LiveSmokeOptions.TryParse([], out var options, out var error), error);

        Assert.Equal("build", options.Agent);
        Assert.Equal("openai", options.ProviderId);
        Assert.Equal("gpt-5.6-luna", options.ModelId);
        Assert.Equal("low", options.Variant);
        Assert.Equal(5, options.MaxAttempts);
        Assert.Equal("Output pong", options.Prompt);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("6")]
    [InlineData("many")]
    public void ParentAttemptBudgetRejectsValuesOutsideOneThroughFive(string value)
    {
        Assert.False(LiveSmokeOptions.TryParse(["--attempts", value], out _, out var error));
        Assert.Contains("1 through 5", error, StringComparison.Ordinal);
    }

    [Fact]
    public void ExactSelectionRequiresPrimaryAgentModelAndVariantWithoutFallback()
    {
        var capabilities = new OpenCodeSessionCapabilities
        {
            AvailableAgents = [new OpenCodeAgentOption("build", null, OpenCodeAgentMode.Primary, false, false)],
            CurrentAgent = "build",
            AvailableModels = [new OpenCodeModelOption("openai", "gpt-5.6-luna", "GPT 5.6 Luna", ["low", "max"], true)],
            CurrentModel = new OpenCodeModelSelection("openai", "gpt-5.6-luna", "low"),
            AvailableVariants = ["low", "max"],
            CurrentVariant = "low",
        };

        var selection = LiveSmokeValidation.RequireExactSelection(
            capabilities,
            "build",
            "openai",
            "gpt-5.6-luna",
            "low");

        Assert.Equal(new OpenCodeModelSelection("openai", "gpt-5.6-luna", "low"), selection);
        Assert.Throws<InvalidOperationException>(() => LiveSmokeValidation.RequireExactSelection(
            capabilities,
            "build",
            "openai",
            "gpt-5.6-luna",
            "medium"));
    }

    [Theory]
    [InlineData("pong")]
    [InlineData("Pong.")]
    [InlineData("`pong`")]
    public void PongResponseCheckIsDeterministic(string response)
    {
        Assert.True(LiveSmokeValidation.IsPongResponse(response));
        Assert.False(LiveSmokeValidation.IsPongResponse("ping"));
    }

    [Fact]
    public void TerminalVisualCheckAllowsAlwaysPresentStopButtonButRejectsRespondingStatus()
    {
        Assert.False(LiveSmokeValidation.HasActiveRunStatus(["pong", "Stop", "Send"]));
        Assert.True(LiveSmokeValidation.HasActiveRunStatus(["pong", "Responding", "Stop", "Send"]));
    }

    [Fact]
    public void ProfileCopyUsesRunLocalMetadataAndPreservesAuthContent()
    {
        using var temporary = new TemporaryDirectory();
        var sourceProfile = Path.Combine(temporary.Path, "source-profile");
        var sourceConfig = Path.Combine(sourceProfile, "sidecar-state", "config");
        var sourceData = Path.Combine(sourceProfile, "sidecar-state", "data");
        Directory.CreateDirectory(Path.Combine(sourceConfig, "agents"));
        Directory.CreateDirectory(sourceData);
        File.WriteAllText(Path.Combine(sourceConfig, "opencode.json"), "{\"default_agent\":\"build\"}");
        File.WriteAllText(Path.Combine(sourceConfig, "agents", "build.md"), "# Build");
        var auth = Path.Combine(sourceData, "auth.json");
        File.WriteAllText(auth, "{\"provider\":{\"type\":\"oauth\"}}");

        var runRoot = Path.Combine(temporary.Path, "run");
        Directory.CreateDirectory(runRoot);
        var prepared = LiveSmokeProfile.Prepare(sourceProfile, runRoot);

        Assert.Equal(2, prepared.ConfigFileCount);
        Assert.True(File.Exists(Path.Combine(prepared.EnvironmentRoot, "environment-metadata.json")));
        Assert.Equal(
            File.ReadAllBytes(auth),
            File.ReadAllBytes(Path.Combine(prepared.EnvironmentRoot, "sidecar-state", "data", "auth.json")));
        Assert.True(Directory.Exists(prepared.RuntimeStorageRoot));
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        internal TemporaryDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "oca-live-smoke-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        internal string Path { get; }

        public void Dispose()
        {
            try
            {
                Directory.Delete(Path, recursive: true);
            }
            catch
            {
            }
        }
    }
}
