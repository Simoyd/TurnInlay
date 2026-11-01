using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using OpenCodeAvalonia.Controls;
using OpenCodeAvalonia.Core;
using OpenCodeAvalonia.Runtime;
using OpenCodeAvalonia.Testing;

namespace OpenCodeAvalonia.Runtime.Tests;

[Collection(RuntimeHeadlessCollection.Name)]
public sealed class OpenCodeRuntimeSmokeTests : IDisposable
{
    private static readonly TimeSpan AggregateSmokeDeadline = TimeSpan.FromSeconds(75);
    private readonly SharedHeadlessTestSession _headless;
    private readonly TestAggregateDeadline _aggregateDeadline;

    public OpenCodeRuntimeSmokeTests(RuntimeHeadlessFixture fixture)
    {
        _headless = fixture.Headless;
        _aggregateDeadline = new TestAggregateDeadline(nameof(OpenCodeRuntimeSmokeTests), AggregateSmokeDeadline);
    }

    public void Dispose() => _aggregateDeadline.Dispose();

    private CancellationToken AggregateToken => _aggregateDeadline.Token;

    [Theory]
    [InlineData("success")]
    [InlineData("exhausted")]
    [InlineData("interrupted")]
    [InlineData("stopped")]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task CustomSidecarRetryFactsSurviveLiveGetAndReattach(string outcome)
    {
        var testName = nameof(CustomSidecarRetryFactsSurviveLiveGetAndReattach);
        _ = GetRequiredArtifactRoot(testName);
        var workspace = CreateTemporaryWorkspace(testName);
        var environmentRoot = CreateTemporaryEnvironmentRoot(testName);
        var stateRoot = GetSidecarEnvironmentRoot(environmentRoot);
        await using var provider = await OpenAICompatibleCaptureServer.StartAsync();
        provider.RetryOutcome = outcome;
        var variables = new[] { "OPENCODE_CONFIG_CONTENT", "OPENCODE_CONFIG", "OPENCODE_DISABLE_PROJECT_CONFIG", "OPENCODE_AVALONIA_ENVIRONMENT_ROOT" }
            .ToDictionary(name => name, Environment.GetEnvironmentVariable);
        OpenCodeSidecarLease? lease = null;
        IOpenCodeSession? session = null;
        try
        {
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", null);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", null);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", "1");
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", stateRoot);
            WriteOpenAICompatibleConfig(stateRoot, provider.BaseUri);
            lease = await OpenCodeSharedSidecarLeaseManager.Shared.AcquireAsync(
                new OpenCodeSidecarLeaseRequest(workspace, "127.0.0.1", 0, false, SidecarEnvironmentRoot: stateRoot), AggregateToken);
            using var client = CreateSidecarHttpClient(lease.Endpoint, lease.Credentials, workspace);
            var configuration = new OpenCodeRuntimeConfiguration
            {
                WorkspacePath = workspace, PrivateSidecarStateRoot = stateRoot,
                CreateSessionOnStart = true, RestoreLatestAutosaveOnStart = false,
                PreferredModel = new OpenCodeModelSelection("test", "test-model"),
            };
            session = await OpenCodeRuntime.StartSessionAsync(configuration, GetRuntimeStorageRoot(environmentRoot), cancellationToken: AggregateToken);
            session.Changed += (_, _) =>
            {
                if (session.Messages.SelectMany(message => message.Parts).OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "partial attempt"))
                    provider.RetryPartialObserved.TrySetResult();
            };
            await session.SubmitAsync("OCA_RETRY_PROOF", AggregateToken);
            if (outcome == "interrupted")
            {
                // The durable marker is published before the separate live retry status.
                await WaitUntilAsync(() => session.Messages.SelectMany(message => message.Parts).OfType<OpenCodeRetryMessagePart>().Any()
                        && session.StatusText.Contains("Retry", StringComparison.OrdinalIgnoreCase),
                    _aggregateDeadline.Remaining(testName, TimeSpan.FromSeconds(30)));
                Assert.Contains("Retry", session.StatusText, StringComparison.OrdinalIgnoreCase);
                await session.CancelAsync(AggregateToken);
            }
            await WaitUntilAsync(() => session.State == OpenCodeSessionState.Ready
                    && session.Messages.Any(message => message.Role == OpenCodeMessageRole.Assistant && message.Metadata.CompletedAt is not null),
                _aggregateDeadline.Remaining(testName, TimeSpan.FromSeconds(30)));
            var assistant = Assert.Single(session.Messages, message => message.Role == OpenCodeMessageRole.Assistant);
            var markers = assistant.Parts.OfType<OpenCodeRetryMessagePart>().ToArray();
            Assert.Equal(outcome == "exhausted" ? 5 : outcome == "stopped" ? 0 : 1, markers.Length);
            Assert.Equal(outcome == "exhausted" ? 6 : outcome == "success" ? 2 : 1, provider.RetryRequests);
            if (markers.Length > 0)
            {
                Assert.Equal(Enumerable.Range(1, markers.Length), markers.Select(marker => marker.Attempt));
                Assert.All(markers, marker => Assert.Equal(5, marker.MaxRetries));
                Assert.Equal(outcome switch { "success" => OpenCodeRetryDisposition.Completed, "exhausted" => OpenCodeRetryDisposition.Exhausted, _ => OpenCodeRetryDisposition.Interrupted }, markers[^1].Disposition);
                Assert.Equal(outcome != "interrupted", markers[^1].StartedAt is not null);
            }
            Assert.Equal(outcome != "success", assistant.Metadata.Failure is not null);
            Assert.Equal(outcome == "interrupted", assistant.Metadata.Failure?.IsInterrupted ?? false);
            if (outcome is "success" or "exhausted")
            {
                Assert.Contains(assistant.Parts.OfType<OpenCodeTextMessagePart>(), part => part.Text == "partial attempt");
                Assert.Contains(assistant.Parts.OfType<OpenCodeReasoningMessagePart>(), part => part.Text == "first thought" && part.CompletedAt is not null);
            }
            using var persisted = JsonDocument.Parse(await client.GetStringAsync($"/session/{session.SessionId}/message/{assistant.Id}", AggregateToken));
            Assert.Equal(markers.Length, persisted.RootElement.GetProperty("parts").EnumerateArray().Count(part => part.GetProperty("type").GetString() == "retry"));
            Assert.Equal(outcome != "success", persisted.RootElement.GetProperty("info").TryGetProperty("error", out _));
            var sessionId = session.SessionId;
            await session.DisposeAsync();
            session = await OpenCodeRuntime.StartSessionAsync(configuration with { ExistingSessionId = sessionId, CreateSessionOnStart = false },
                GetRuntimeStorageRoot(environmentRoot), cancellationToken: AggregateToken);
            var recalled = Assert.Single(session.Messages, message => message.Id == assistant.Id);
            Assert.Equal(assistant.Metadata.Failure, recalled.Metadata.Failure);
            Assert.Equal(markers, recalled.Parts.OfType<OpenCodeRetryMessagePart>());
            Assert.Equal(OpenCodeSessionState.Ready, session.State);
            await _headless.Dispatch(async () =>
            {
                var control = new OpenCodeControl { Session = session };
                var window = new Window { Width = 360, Height = 700, Content = control };
                try
                {
                    window.Show();
                    await WaitForPumpedTaskControlLayoutAsync(AggregateToken);
                    var text = window.GetVisualDescendants().OfType<TextBlock>().Where(block => block.IsEffectivelyVisible).Select(block => block.Text ?? "").ToArray();
                    Assert.Contains(text, value => value.Contains(outcome == "success" ? "Attempt failed" : outcome == "interrupted" ? "Interrupted — stopped" : "Prompt failed — stopped", StringComparison.Ordinal));
                }
                finally { window.Close(); }
                return true;
            }, AggregateToken);
            provider.RetryOutcome = null;
            await session.SubmitAsync("next independent prompt", AggregateToken);
            await WaitUntilAsync(() => session.State == OpenCodeSessionState.Ready, _aggregateDeadline.Remaining(testName, TimeSpan.FromSeconds(30)),
                () => $"State={session.State}; requests={provider.RequestBodyCount}; messages={string.Join(',', session.Messages.Select(message => $"{message.Role}/{message.Metadata.FinishReason}/{message.Metadata.CompletedAt is not null}/{message.Metadata.Failure?.Category}"))}");
        }
        catch (Xunit.Sdk.XunitException exception) when (session is not null && lease is not null)
        {
            string diagnostic;
            try
            {
                using var client = CreateSidecarHttpClient(lease.Endpoint, lease.Credentials, workspace);
                using var canonical = JsonDocument.Parse(await client.GetStringAsync($"/session/{session.SessionId}/message?limit=50", AggregateToken));
                using var statuses = JsonDocument.Parse(await client.GetStringAsync("/session/status", AggregateToken));
                var status = statuses.RootElement.TryGetProperty(session.SessionId, out var value) ? value.GetProperty("type").GetString() : "idle";
                var shape = canonical.RootElement.EnumerateArray().Select(item =>
                {
                    var info = item.GetProperty("info");
                    var retryFacts = item.GetProperty("parts").EnumerateArray().Where(part => part.GetProperty("type").GetString() == "retry")
                        .Select(part => $"{part.GetProperty("id").GetString()}/{part.GetProperty("attempt")}/{part.GetProperty("time")}");
                    return $"{info.GetProperty("id").GetString()}/{info.GetProperty("role").GetString()}/parent:{(info.TryGetProperty("parentID", out var parent) ? parent.GetString() : "none")}/finish:{(info.TryGetProperty("finish", out var finish) ? finish.GetString() : "none")}/time:{info.GetProperty("time")}/error:{(info.TryGetProperty("error", out var error) ? error.GetProperty("name").GetString() : "none")}/parts:{item.GetProperty("parts").GetArrayLength()}/retries:[{string.Join(',', retryFacts)}]";
                });
                diagnostic = $"upstream={status}; canonical=[{string.Join(',', shape)}]; runtime=[{string.Join(',', session.Messages.Select(message => $"{message.Id}/{message.Role}/{message.Metadata.FinishReason}/{message.Metadata.CompletedAt}"))}]; {provider.RetryRequestShape}";
            }
            catch (Exception diagnosticException)
            {
                diagnostic = $"diagnostic unavailable: {diagnosticException.GetType().Name}";
            }
            throw new Xunit.Sdk.XunitException(exception.Message + "; " + diagnostic);
        }
        finally
        {
            provider.RetryPartialObserved.TrySetResult();
            if (session is not null) await session.DisposeAsync();
            if (lease is not null) await lease.DisposeAsync();
            foreach (var variable in variables) Environment.SetEnvironmentVariable(variable.Key, variable.Value);
            TryDeleteDirectory(environmentRoot);
            TryDeleteDirectory(workspace);
        }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task CustomSidecarArtifactDeliversAutomaticChildCompactionSummaryToParentTask()
    {
        var testName = nameof(CustomSidecarArtifactDeliversAutomaticChildCompactionSummaryToParentTask);
        var artifactRoot = GetRequiredArtifactRoot(testName);
        var workspace = CreateTemporaryWorkspace(testName);
        var environmentRoot = CreateTemporaryEnvironmentRoot(testName);
        var stateRoot = GetSidecarEnvironmentRoot(environmentRoot);
        await using var provider = await OpenAICompatibleCaptureServer.StartAsync();
        provider.CompactionTaskProof = true;
        var variables = new[] { "OPENCODE_CONFIG_CONTENT", "OPENCODE_CONFIG", "OPENCODE_DISABLE_PROJECT_CONFIG", "OPENCODE_AVALONIA_ENVIRONMENT_ROOT" }
            .ToDictionary(name => name, Environment.GetEnvironmentVariable);
        OpenCodeSidecarLease? lease = null;
        IOpenCodeSession? session = null;
        try
        {
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", null);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", null);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", "1");
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", stateRoot);
            WriteOpenAICompatibleConfig(stateRoot, provider.BaseUri, buildSteps: 4);
            var plugin = Path.Combine(stateRoot, "config", "no-compaction-continuation.mjs");
            File.WriteAllText(plugin, "export default async () => ({ 'experimental.compaction.autocontinue': async (_input, output) => { output.enabled = false } })");
            var configPath = Path.Combine(stateRoot, "config", "opencode.json");
            var config = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(configPath))!;
            config["plugin"] = new System.Text.Json.Nodes.JsonArray(new Uri(plugin).AbsoluteUri);
            config["permission"] = "allow";
            File.WriteAllText(configPath, config.ToJsonString());

            lease = await OpenCodeSharedSidecarLeaseManager.Shared.AcquireAsync(
                new OpenCodeSidecarLeaseRequest(workspace, "127.0.0.1", 0, false, SidecarEnvironmentRoot: stateRoot), AggregateToken);
            using var client = CreateSidecarHttpClient(lease.Endpoint, lease.Credentials, workspace);
            session = await OpenCodeRuntime.StartSessionAsync(new OpenCodeRuntimeConfiguration
            {
                WorkspacePath = workspace,
                PrivateSidecarStateRoot = stateRoot,
                CreateSessionOnStart = true,
                RestoreLatestAutosaveOnStart = false,
                SessionTitle = "Automatic child compaction proof",
                PreferredModel = new OpenCodeModelSelection("test", "test-model"),
            }, GetRuntimeStorageRoot(environmentRoot), cancellationToken: AggregateToken);
            await session.SubmitAsync("OCA_COMPACTION_PARENT", AggregateToken);
            await WaitForSidecarTranscriptTextAsync(client, session.SessionId, "parent received compacted result",
                _aggregateDeadline.Remaining(testName, TimeSpan.FromSeconds(60)), AggregateToken);
            await WaitUntilAsync(() => session.State == OpenCodeSessionState.Ready,
                _aggregateDeadline.Remaining(testName, TimeSpan.FromSeconds(30)));
            using var parent = JsonDocument.Parse(await client.GetStringAsync($"/session/{session.SessionId}/message?limit=50", AggregateToken));
            var task = Assert.Single(parent.RootElement.EnumerateArray().SelectMany(message => message.GetProperty("parts").EnumerateArray())
                .Where(part => part.GetProperty("type").GetString() == "tool" && part.GetProperty("tool").GetString() == "task"));
            var taskState = task.GetProperty("state");
            Assert.Equal("completed", taskState.GetProperty("status").GetString());
            Assert.Contains("<task_result>\nexact artifact child summary\n</task_result>", taskState.GetProperty("output").GetString());
            var metadata = taskState.GetProperty("metadata");
            var childId = metadata.GetProperty("sessionId").GetString();
            using var child = JsonDocument.Parse(await client.GetStringAsync($"/session/{childId}/message?limit=50", AggregateToken));
            var assistants = child.RootElement.EnumerateArray().Where(message => message.GetProperty("info").GetProperty("role").GetString() == "assistant").ToArray();
            Assert.Equal(2, assistants.Length);
            Assert.True(assistants[1].GetProperty("info").GetProperty("summary").GetBoolean());
            Assert.Equal("exact artifact child summary", Assert.Single(assistants[1].GetProperty("parts").EnumerateArray()
                .Where(part => part.GetProperty("type").GetString() == "text")).GetProperty("text").GetString());
            Assert.DoesNotContain(assistants[0].GetProperty("parts").EnumerateArray(), part => part.GetProperty("type").GetString() == "text");
            Assert.Equal(child.RootElement[0].GetProperty("info").GetProperty("id").GetString(), metadata.GetProperty("childTurnMessageId").GetString());
            Assert.Equal(2, provider.CompactionChildRequests);
            Assert.Equal(2, provider.CompactionParentRequests);
            Assert.False(string.IsNullOrWhiteSpace(artifactRoot));
        }
        finally
        {
            if (session is not null) await session.DisposeAsync();
            if (lease is not null) await lease.DisposeAsync();
            foreach (var variable in variables) Environment.SetEnvironmentVariable(variable.Key, variable.Value);
            TryDeleteDirectory(environmentRoot);
            TryDeleteDirectory(workspace);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task CustomSidecarArtifactSourceCutConvergesInSelectedEventTopology(bool managedTopology)
    {
        _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactSourceCutConvergesInSelectedEventTopology), AggregateSmokeDeadline);
        var testName = $"{nameof(CustomSidecarArtifactSourceCutConvergesInSelectedEventTopology)}-{(managedTopology ? "managed" : "advanced")}";
        var artifactRoot = GetRequiredArtifactRoot(testName);
        var workspace = CreateTemporaryWorkspace(testName);
        var poisonedPathDirectory = CreatePoisonedOpencodeDirectory();
        var environmentRoot = CreateTemporaryEnvironmentRoot(testName);
        await using var provider = await OpenAICompatibleCaptureServer.StartAsync();
        var originalPath = Environment.GetEnvironmentVariable("PATH");
        var originalDevLaunch = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH");
        var originalAssetRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT");
        var originalUpstreamRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT");
        var originalConfigContent = Environment.GetEnvironmentVariable("OPENCODE_CONFIG_CONTENT");
        var originalConfig = Environment.GetEnvironmentVariable("OPENCODE_CONFIG");
        var originalDisableProjectConfig = Environment.GetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG");
        var originalEnvironmentRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT");
        OpenCodeSidecarLease? lease = null;
        OpenCodeRuntimeSession? runtime = null;
        HttpClient? producerClient = null;
        var releaseHeldEvent = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        try
        {
            Environment.SetEnvironmentVariable("PATH", poisonedPathDirectory + Path.PathSeparator + RemoveGlobalNpmBin(originalPath));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", "0");
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", artifactRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", GetSidecarEnvironmentRoot(environmentRoot));
            WriteOpenAICompatibleConfig(GetSidecarEnvironmentRoot(environmentRoot), provider.BaseUri);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", null);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", null);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", "1");

            _ = await AssertResolvedCustomOverrideSidecarAsync(artifactRoot, poisonedPathDirectory, environmentRoot, testName, AggregateToken);
            lease = await OpenCodeSharedSidecarLeaseManager.Shared.AcquireAsync(
                new OpenCodeSidecarLeaseRequest(
                    workspace,
                    "127.0.0.1",
                    0,
                    false,
                    SidecarEnvironmentRoot: GetSidecarEnvironmentRoot(environmentRoot)),
                AggregateToken);
            producerClient = CreateSidecarHttpClient(lease.Endpoint, lease.Credentials, workspace);

            var configuration = new OpenCodeRuntimeConfiguration
            {
                WorkspacePath = workspace,
                PrivateSidecarStateRoot = GetSidecarEnvironmentRoot(environmentRoot),
                CreateSessionOnStart = true,
                RestoreLatestAutosaveOnStart = false,
                SessionTitle = $"Source cut {managedTopology}",
                PreferredModel = new OpenCodeModelSelection("test", "test-model"),
                ServerEndpoint = managedTopology ? null : lease.Endpoint,
                ServerWorkspacePath = managedTopology ? null : workspace,
            };
            if (managedTopology)
            {
                runtime = Assert.IsType<OpenCodeRuntimeSession>(await OpenCodeRuntime.StartSessionAsync(
                    configuration,
                    GetRuntimeStorageRoot(environmentRoot), cancellationToken: AggregateToken));
            }
            else
            {
                var runtimeClient = CreateSidecarHttpClient(lease.Endpoint, lease.Credentials, workspace);
                runtime = new OpenCodeRuntimeSession(
                    configuration,
                    runtimeClient,
                    GetRuntimeStorageRoot(environmentRoot));
                await runtime.InitializeAsync(AggregateToken);
            }

            Assert.Equal(managedTopology, GetPrivateField(runtime, "_globalEventSubscription") is not null);
            var heldEventObserved = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var held = 0;
            runtime.SelectedEventBeforeApplyForTestingAsync = async (payload, cancellationToken) =>
            {
                if (!payload.Contains("provider proof reply", StringComparison.Ordinal)
                    || Interlocked.CompareExchange(ref held, 1, 0) != 0)
                {
                    return;
                }

                heldEventObserved.TrySetResult();
                await releaseHeldEvent.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            };

            var prompt = $"OCA source-cut {(managedTopology ? "managed" : "advanced")} {Guid.NewGuid():N}";
            var promptMessageId = $"msg_{Guid.NewGuid():N}";
            var producerPost = producerClient.PostAsJsonAsync(
                $"/session/{Uri.EscapeDataString(runtime.SessionId)}/prompt_async",
                new
                {
                    messageID = promptMessageId,
                    model = new { providerID = "test", modelID = "test-model" },
                    parts = new object[] { new { type = "text", text = prompt } },
                });

            await provider.WaitForRequestBodyAsync(body => body.Contains(prompt, StringComparison.Ordinal), _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactSourceCutConvergesInSelectedEventTopology) + " stage", TimeSpan.FromSeconds(60)), cancellationToken: AggregateToken);
            await heldEventObserved.Task.WaitAsync(_aggregateDeadline.Remaining(nameof(CustomSidecarArtifactSourceCutConvergesInSelectedEventTopology) + " stage", TimeSpan.FromSeconds(60)));
            await WaitForSidecarTranscriptTextAsync(
                producerClient,
                runtime.SessionId,
                "provider proof reply",
                _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactSourceCutConvergesInSelectedEventTopology) + " stage", TimeSpan.FromSeconds(30)),
                AggregateToken);

            await InvokeRefreshAllAsync(runtime, OpenCodeSessionChangeKind.Transcript, AggregateToken);
            Assert.Contains(runtime.Messages, message =>
                message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text.Contains("provider proof reply", StringComparison.Ordinal)));

            releaseHeldEvent.TrySetResult();
            using var producerResponse = await producerPost.WaitAsync(_aggregateDeadline.Remaining(nameof(CustomSidecarArtifactSourceCutConvergesInSelectedEventTopology) + " stage", TimeSpan.FromSeconds(60)));
            producerResponse.EnsureSuccessStatusCode();
            await WaitUntilAsync(() => runtime.State == OpenCodeSessionState.Ready, _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactSourceCutConvergesInSelectedEventTopology) + " stage", TimeSpan.FromSeconds(30)));
            var finalReply = Assert.Single(runtime.Messages, message =>
                message.Parts.OfType<OpenCodeTextMessagePart>().Any(part =>
                    part.Text.Contains("provider proof reply", StringComparison.Ordinal)));
            Assert.Single(finalReply.Parts.OfType<OpenCodeTextMessagePart>(), part =>
                part.Text.Contains("provider proof reply", StringComparison.Ordinal));
            Assert.Contains(finalReply.Diagnostics, diagnostic =>
                (diagnostic.Key == "input" || diagnostic.Key == "total")
                && long.TryParse(diagnostic.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var tokens)
                && tokens > 0);
            Assert.Equal(managedTopology, GetPrivateField(runtime, "_globalEventSubscription") is not null);
        }
        finally
        {
            releaseHeldEvent.TrySetResult();
            if (runtime is not null)
            {
                await runtime.DisposeAsync();
            }

            producerClient?.Dispose();
            if (lease is not null)
            {
                await lease.DisposeAsync();
            }

            Environment.SetEnvironmentVariable("PATH", originalPath);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", originalDevLaunch);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", originalAssetRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", originalUpstreamRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", originalEnvironmentRoot);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", originalConfigContent);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", originalConfig);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", originalDisableProjectConfig);
            TryDeleteDirectory(poisonedPathDirectory);
            TryDeleteDirectory(environmentRoot);
            TryDeleteDirectory(workspace);
        }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task CustomSidecarArtifactContinuesUnknownFinishBeforePublishingReady()
    {
        var testName = nameof(CustomSidecarArtifactContinuesUnknownFinishBeforePublishingReady);
        _aggregateDeadline.Remaining(testName, AggregateSmokeDeadline);
        var artifactRoot = GetRequiredArtifactRoot(testName);
        var workspace = CreateTemporaryWorkspace(testName);
        var poisonedPathDirectory = CreatePoisonedOpencodeDirectory();
        var environmentRoot = CreateTemporaryEnvironmentRoot(testName);
        await using var provider = await OpenAICompatibleCaptureServer.StartAsync();
        var prompt = $"OCA unknown-finish continuation {Guid.NewGuid():N}";
        var script = provider.ConfigureUnknownFinishProof(prompt);
        var originalPath = Environment.GetEnvironmentVariable("PATH");
        var originalDevLaunch = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH");
        var originalAssetRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT");
        var originalUpstreamRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT");
        var originalConfigContent = Environment.GetEnvironmentVariable("OPENCODE_CONFIG_CONTENT");
        var originalConfig = Environment.GetEnvironmentVariable("OPENCODE_CONFIG");
        var originalDisableProjectConfig = Environment.GetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG");
        var originalEnvironmentRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT");

        try
        {
            Environment.SetEnvironmentVariable("PATH", poisonedPathDirectory + Path.PathSeparator + RemoveGlobalNpmBin(originalPath));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", "0");
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", artifactRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", GetSidecarEnvironmentRoot(environmentRoot));
            WriteOpenAICompatibleConfig(GetSidecarEnvironmentRoot(environmentRoot), provider.BaseUri);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", null);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", null);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", "1");

            await using var session = await OpenCodeRuntime.StartSessionAsync(
                new OpenCodeRuntimeConfiguration
                {
                    WorkspacePath = workspace,
                    PrivateSidecarStateRoot = GetSidecarEnvironmentRoot(environmentRoot),
                    PreferredModel = new OpenCodeModelSelection("test", "test-model"),
                    RestoreLatestAutosaveOnStart = false,
                },
                GetRuntimeStorageRoot(environmentRoot), cancellationToken: AggregateToken);
            _ = await AssertResolvedCustomOverrideSidecarAsync(
                artifactRoot,
                poisonedPathDirectory,
                environmentRoot,
                testName,
                AggregateToken);

            var terminalStateBeforeFinalRelease = 0;
            session.Changed += (_, _) =>
            {
                if (script.UnknownResponseStarted.Task.IsCompleted
                    && session.State is OpenCodeSessionState.Ready or OpenCodeSessionState.Faulted or OpenCodeSessionState.Disposed
                    && !script.FinalRelease.Task.IsCompleted)
                {
                    Interlocked.Exchange(ref terminalStateBeforeFinalRelease, 1);
                }
            };

            await session.SubmitAsync(prompt, AggregateToken);
            await script.SecondRequestEntered.Task.WaitAsync(
                _aggregateDeadline.Remaining(testName + " successor request", TimeSpan.FromSeconds(60)));

            Assert.Equal(2, script.RequestCount);
            Assert.NotEqual(OpenCodeSessionState.Ready, session.State);
            Assert.NotEqual(OpenCodeSessionState.Faulted, session.State);
            Assert.NotEqual(OpenCodeSessionState.Disposed, session.State);
            Assert.Equal(0, Volatile.Read(ref terminalStateBeforeFinalRelease));

            script.FinalRelease.TrySetResult();
            await WaitUntilAsync(
                () => session.Messages.SelectMany(static message => message.Parts)
                    .OfType<OpenCodeTextMessagePart>()
                    .Any(static part => part.Text.Contains("final after unknown", StringComparison.Ordinal)),
                _aggregateDeadline.Remaining(testName + " final projection", TimeSpan.FromSeconds(30)));
            await WaitUntilAsync(
                () => session.State == OpenCodeSessionState.Ready,
                _aggregateDeadline.Remaining(testName + " terminal ready", TimeSpan.FromSeconds(30)));

            Assert.Equal(2, script.RequestCount);
            Assert.Equal(OpenCodeSessionState.Ready, session.State);
        }
        finally
        {
            script.FinalRelease.TrySetResult();
            Environment.SetEnvironmentVariable("PATH", originalPath);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", originalDevLaunch);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", originalAssetRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", originalUpstreamRoot);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", originalConfigContent);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", originalConfig);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", originalDisableProjectConfig);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", originalEnvironmentRoot);
            TryDeleteDirectory(poisonedPathDirectory);
            TryDeleteDirectory(environmentRoot);
            TryDeleteDirectory(workspace);
        }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task CustomSidecarArtifactExposesNoContextModelAndEffectiveDefault()
    {
        var testName = nameof(CustomSidecarArtifactExposesNoContextModelAndEffectiveDefault);
        _aggregateDeadline.Remaining(testName, AggregateSmokeDeadline);
        var artifactRoot = GetRequiredArtifactRoot(testName);
        var workspace = CreateTemporaryWorkspace(testName);
        var poisonedPathDirectory = CreatePoisonedOpencodeDirectory();
        var environmentRoot = CreateTemporaryEnvironmentRoot(testName);
        var originalPath = Environment.GetEnvironmentVariable("PATH");
        var originalDevLaunch = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH");
        var originalAssetRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT");
        var originalUpstreamRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT");
        var originalConfigContent = Environment.GetEnvironmentVariable("OPENCODE_CONFIG_CONTENT");
        var originalConfig = Environment.GetEnvironmentVariable("OPENCODE_CONFIG");
        var originalDisableProjectConfig = Environment.GetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG");
        var originalEnvironmentRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT");
        OpenCodeRuntimeSession? runtime = null;

        try
        {
            Environment.SetEnvironmentVariable("PATH", poisonedPathDirectory + Path.PathSeparator + RemoveGlobalNpmBin(originalPath));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", "0");
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", artifactRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", GetSidecarEnvironmentRoot(environmentRoot));
            WriteProviderCatalogParityConfig(GetSidecarEnvironmentRoot(environmentRoot));
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", null);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", null);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", "1");

            _ = await AssertResolvedCustomOverrideSidecarAsync(
                artifactRoot,
                poisonedPathDirectory,
                environmentRoot,
                testName,
                AggregateToken);
            runtime = Assert.IsType<OpenCodeRuntimeSession>(await OpenCodeRuntime.StartSessionAsync(
                new OpenCodeRuntimeConfiguration
                {
                    WorkspacePath = workspace,
                    PrivateSidecarStateRoot = GetSidecarEnvironmentRoot(environmentRoot),
                    CreateSessionOnStart = false,
                    RestoreLatestAutosaveOnStart = false,
                },
                GetRuntimeStorageRoot(environmentRoot),
                cancellationToken: AggregateToken));

            Assert.Equal(OpenCodeRuntimeRouteSupport.Supported, runtime.Capabilities.ProviderCatalogRouteState);
            Assert.Equal(2, runtime.Capabilities.AvailableModels.Count);
            Assert.Null(runtime.Capabilities.AvailableModels.Single(model => model.ModelId == "no-context").ContextWindowTokens);
            Assert.Equal(64_000, runtime.Capabilities.AvailableModels.Single(model => model.ModelId == "known-context").ContextWindowTokens);
            Assert.Equal(new OpenCodeModelSelection("runtime-catalog", "no-context"), runtime.Capabilities.CurrentModel);
        }
        finally
        {
            if (runtime is not null)
            {
                await runtime.DisposeAsync();
            }

            Environment.SetEnvironmentVariable("PATH", originalPath);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", originalDevLaunch);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", originalAssetRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", originalUpstreamRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", originalEnvironmentRoot);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", originalConfigContent);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", originalConfig);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", originalDisableProjectConfig);
            TryDeleteDirectory(poisonedPathDirectory);
            TryDeleteDirectory(environmentRoot);
            TryDeleteDirectory(workspace);
        }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task CustomSidecarArtifactLoadsProviderFreePersistedTranscriptAbove80MiB()
    {
        const int repeatedCharacters = TranscriptSizeParityTestContent.FormerLargeBodyLimitBytes + 4096;
        const string messageId = "msg_oca_transcript_size_parity";
        var testName = nameof(CustomSidecarArtifactLoadsProviderFreePersistedTranscriptAbove80MiB);
        _aggregateDeadline.Remaining(testName, AggregateSmokeDeadline);
        var artifactRoot = GetRequiredArtifactRoot(testName);
        var workspace = CreateTemporaryWorkspace(testName);
        var poisonedPathDirectory = CreatePoisonedOpencodeDirectory();
        var environmentRoot = CreateTemporaryEnvironmentRoot(testName);
        var originalPath = Environment.GetEnvironmentVariable("PATH");
        var originalDevLaunch = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH");
        var originalAssetRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT");
        var originalUpstreamRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT");
        var originalConfigContent = Environment.GetEnvironmentVariable("OPENCODE_CONFIG_CONTENT");
        var originalConfig = Environment.GetEnvironmentVariable("OPENCODE_CONFIG");
        var originalDisableProjectConfig = Environment.GetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG");
        var originalEnvironmentRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT");
        OpenCodeSidecarLease? lease = null;
        HttpClient? producerClient = null;
        OpenCodeRuntimeSession? runtime = null;

        try
        {
            Environment.SetEnvironmentVariable("PATH", poisonedPathDirectory + Path.PathSeparator + RemoveGlobalNpmBin(originalPath));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", "0");
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", artifactRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", GetSidecarEnvironmentRoot(environmentRoot));
            WriteOpenAICompatibleConfig(GetSidecarEnvironmentRoot(environmentRoot), new Uri("http://127.0.0.1:1/"));
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", null);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", null);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", "1");

            var resolvedSidecar = await AssertResolvedCustomOverrideSidecarAsync(
                artifactRoot,
                poisonedPathDirectory,
                environmentRoot,
                testName,
                AggregateToken);
            lease = await OpenCodeSharedSidecarLeaseManager.Shared.AcquireAsync(
                new OpenCodeSidecarLeaseRequest(
                    workspace,
                    "127.0.0.1",
                    0,
                    false,
                    SidecarEnvironmentRoot: GetSidecarEnvironmentRoot(environmentRoot)),
                AggregateToken);
            producerClient = CreateSidecarHttpClient(lease.Endpoint, lease.Credentials, workspace);
            producerClient.Timeout = Timeout.InfiniteTimeSpan;

            using var createResponse = await producerClient.PostAsJsonAsync(
                "/session",
                new { title = "Provider-free transcript size parity" },
                AggregateToken);
            Assert.Equal(HttpStatusCode.OK, createResponse.StatusCode);
            using var created = JsonDocument.Parse(await createResponse.Content.ReadAsStringAsync(AggregateToken));
            var persistedSessionId = created.RootElement.GetProperty("id").GetString();
            Assert.False(string.IsNullOrWhiteSpace(persistedSessionId));

            using var seedRequest = new HttpRequestMessage(
                HttpMethod.Post,
                $"/session/{Uri.EscapeDataString(persistedSessionId!)}/message")
            {
                Content = TranscriptSizeParityTestContent.CreateNoReplySeedContent(messageId, repeatedCharacters),
            };
            using var seedResponse = await producerClient.SendAsync(
                seedRequest,
                HttpCompletionOption.ResponseHeadersRead,
                AggregateToken);
            Assert.True(
                seedResponse.IsSuccessStatusCode,
                $"Selected sidecar rejected the provider-free persisted transcript seed; status was {(int)seedResponse.StatusCode} {seedResponse.StatusCode}.");

            runtime = Assert.IsType<OpenCodeRuntimeSession>(await OpenCodeRuntime.StartSessionAsync(
                new OpenCodeRuntimeConfiguration
                {
                    WorkspacePath = workspace,
                    PrivateSidecarStateRoot = GetSidecarEnvironmentRoot(environmentRoot),
                    ExistingSessionId = persistedSessionId,
                    CreateSessionOnStart = false,
                    RestoreLatestAutosaveOnStart = false,
                },
                GetRuntimeStorageRoot(environmentRoot),
                cancellationToken: AggregateToken));

            var installed = Assert.Single(runtime.Messages, message => message.Id == messageId);
            Assert.Equal(OpenCodeMessageRole.User, installed.Role);
            TranscriptSizeParityTestContent.AssertPayload(
                Assert.Single(installed.Parts.OfType<OpenCodeTextMessagePart>()).Text,
                repeatedCharacters);
            Assert.Equal(OpenCodeRuntimeAcquisitionKind.BuiltInCurrentRid, runtime.AcquisitionKind);
            AssertPathComesFromArtifactRoot(resolvedSidecar.ExecutablePath, artifactRoot);
        }
        finally
        {
            if (runtime is not null)
            {
                await runtime.DisposeAsync();
            }
            producerClient?.Dispose();
            if (lease is not null)
            {
                await lease.DisposeAsync();
            }
            Environment.SetEnvironmentVariable("PATH", originalPath);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", originalDevLaunch);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", originalAssetRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", originalUpstreamRoot);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", originalConfigContent);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", originalConfig);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", originalDisableProjectConfig);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", originalEnvironmentRoot);
            TryDeleteDirectory(poisonedPathDirectory);
            TryDeleteDirectory(environmentRoot);
            TryDeleteDirectory(workspace);
        }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task CustomSidecarArtifactAppliesProviderFreeLivePartAbove80MiB()
    {
        const int repeatedCharacters = TranscriptSizeParityTestContent.FormerLargeBodyLimitBytes + 4096;
        const string messageId = "msg_oca_live_event_size_parity";
        var testName = nameof(CustomSidecarArtifactAppliesProviderFreeLivePartAbove80MiB);
        _aggregateDeadline.Remaining(testName, AggregateSmokeDeadline);
        var artifactRoot = GetRequiredArtifactRoot(testName);
        var workspace = CreateTemporaryWorkspace(testName);
        var poisonedPathDirectory = CreatePoisonedOpencodeDirectory();
        var environmentRoot = CreateTemporaryEnvironmentRoot(testName);
        var originalPath = Environment.GetEnvironmentVariable("PATH");
        var originalDevLaunch = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH");
        var originalAssetRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT");
        var originalUpstreamRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT");
        var originalConfigContent = Environment.GetEnvironmentVariable("OPENCODE_CONFIG_CONTENT");
        var originalConfig = Environment.GetEnvironmentVariable("OPENCODE_CONFIG");
        var originalDisableProjectConfig = Environment.GetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG");
        var originalEnvironmentRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT");
        OpenCodeSidecarLease? lease = null;
        HttpClient? producerClient = null;
        OpenCodeRuntimeSession? runtime = null;

        try
        {
            Environment.SetEnvironmentVariable("PATH", poisonedPathDirectory + Path.PathSeparator + RemoveGlobalNpmBin(originalPath));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", "0");
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", artifactRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", GetSidecarEnvironmentRoot(environmentRoot));
            WriteOpenAICompatibleConfig(GetSidecarEnvironmentRoot(environmentRoot), new Uri("http://127.0.0.1:1/"));
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", null);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", null);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", "1");

            var resolvedSidecar = await AssertResolvedCustomOverrideSidecarAsync(
                artifactRoot,
                poisonedPathDirectory,
                environmentRoot,
                testName,
                AggregateToken);
            lease = await OpenCodeSharedSidecarLeaseManager.Shared.AcquireAsync(
                new OpenCodeSidecarLeaseRequest(
                    workspace,
                    "127.0.0.1",
                    0,
                    false,
                    SidecarEnvironmentRoot: GetSidecarEnvironmentRoot(environmentRoot)),
                AggregateToken);
            producerClient = CreateSidecarHttpClient(lease.Endpoint, lease.Credentials, workspace);
            producerClient.Timeout = Timeout.InfiniteTimeSpan;

            runtime = Assert.IsType<OpenCodeRuntimeSession>(await OpenCodeRuntime.StartSessionAsync(
                new OpenCodeRuntimeConfiguration
                {
                    WorkspacePath = workspace,
                    PrivateSidecarStateRoot = GetSidecarEnvironmentRoot(environmentRoot),
                    CreateSessionOnStart = true,
                    RestoreLatestAutosaveOnStart = false,
                },
                GetRuntimeStorageRoot(environmentRoot),
                cancellationToken: AggregateToken));
            Assert.NotNull(GetPrivateField(runtime, "_globalEventSubscription"));

            using var seedResponse = await producerClient.PostAsJsonAsync(
                $"/session/{Uri.EscapeDataString(runtime.SessionId)}/message",
                new
                {
                    messageID = messageId,
                    model = new { providerID = "test", modelID = "test-model" },
                    agent = "build",
                    noReply = true,
                    parts = new[] { new { type = "text", text = "live parity seed" } },
                },
                AggregateToken);
            Assert.Equal(HttpStatusCode.OK, seedResponse.StatusCode);
            using var seeded = JsonDocument.Parse(await seedResponse.Content.ReadAsStringAsync(AggregateToken));
            var partId = seeded.RootElement.GetProperty("parts")[0].GetProperty("id").GetString();
            Assert.False(string.IsNullOrWhiteSpace(partId));
            await WaitUntilAsync(
                () => runtime.Messages.Any(message => message.Id == messageId),
                _aggregateDeadline.Remaining(testName + " seed event", TimeSpan.FromSeconds(15)));

            using var updateRequest = new HttpRequestMessage(
                HttpMethod.Patch,
                $"/session/{Uri.EscapeDataString(runtime.SessionId)}/message/{Uri.EscapeDataString(messageId)}/part/{Uri.EscapeDataString(partId!)}")
            {
                Content = TranscriptSizeParityTestContent.CreateTextPartUpdateContent(
                    runtime.SessionId,
                    messageId,
                    partId!,
                    repeatedCharacters),
            };
            using var updateResponse = await producerClient.SendAsync(
                updateRequest,
                HttpCompletionOption.ResponseHeadersRead,
                AggregateToken);
            Assert.True(
                updateResponse.IsSuccessStatusCode,
                $"Selected sidecar rejected the provider-free live part update; status was {(int)updateResponse.StatusCode} {updateResponse.StatusCode}.");

            await WaitUntilAsync(
                () => runtime.Messages
                    .Where(message => message.Id == messageId)
                    .SelectMany(static message => message.Parts)
                    .OfType<OpenCodeTextMessagePart>()
                    .Any(part => part.Text.Length == TranscriptSizeParityTestContent.PayloadSentinel.Length + repeatedCharacters),
                _aggregateDeadline.Remaining(testName + " live event", TimeSpan.FromSeconds(30)));
            var installed = Assert.Single(runtime.Messages, message => message.Id == messageId);
            TranscriptSizeParityTestContent.AssertPayload(
                Assert.Single(installed.Parts.OfType<OpenCodeTextMessagePart>()).Text,
                repeatedCharacters);
            Assert.Contains(runtime.ExportGlobalHubDiagnosticHistory(), fact =>
                fact.EventType == "message.part.updated"
                && fact.AcquisitionMode == nameof(OpenCodeRuntimeAcquisitionKind.BuiltInCurrentRid)
                && fact.LogicalByteCount > TranscriptSizeParityTestContent.FormerLargeBodyLimitBytes
                && fact.PhysicalLineByteCount > TranscriptSizeParityTestContent.FormerLargeBodyLimitBytes
                && fact.TerminalClassification is null);
            Assert.NotEqual(OpenCodeSessionState.Faulted, runtime.State);
            Assert.Equal(OpenCodeRuntimeAcquisitionKind.BuiltInCurrentRid, runtime.AcquisitionKind);
            AssertPathComesFromArtifactRoot(resolvedSidecar.ExecutablePath, artifactRoot);
        }
        finally
        {
            if (runtime is not null)
            {
                await runtime.DisposeAsync();
            }
            producerClient?.Dispose();
            if (lease is not null)
            {
                await lease.DisposeAsync();
            }
            Environment.SetEnvironmentVariable("PATH", originalPath);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", originalDevLaunch);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", originalAssetRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", originalUpstreamRoot);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", originalConfigContent);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", originalConfig);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", originalDisableProjectConfig);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", originalEnvironmentRoot);
            TryDeleteDirectory(poisonedPathDirectory);
            TryDeleteDirectory(environmentRoot);
            TryDeleteDirectory(workspace);
        }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task CustomSidecarArtifactNormalizesReasoningPartTimingFromFakeProvider()
    {
        _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactNormalizesReasoningPartTimingFromFakeProvider), AggregateSmokeDeadline);
        var artifactRoot = GetRequiredArtifactRoot(nameof(CustomSidecarArtifactNormalizesReasoningPartTimingFromFakeProvider));
        var repoRoot = FindRepoRoot();
        var poisonedPathDirectory = CreatePoisonedOpencodeDirectory();
        var environmentRoot = CreateTemporaryEnvironmentRoot(nameof(CustomSidecarArtifactNormalizesReasoningPartTimingFromFakeProvider));
        await using var provider = await OpenAICompatibleCaptureServer.StartAsync();
        var originalPath = Environment.GetEnvironmentVariable("PATH");
        var originalDevLaunch = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH");
        var originalAssetRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT");
        var originalUpstreamRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT");
        var originalConfigContent = Environment.GetEnvironmentVariable("OPENCODE_CONFIG_CONTENT");
        var originalConfig = Environment.GetEnvironmentVariable("OPENCODE_CONFIG");
        var originalDisableProjectConfig = Environment.GetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG");
        var originalEnvironmentRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT");

        try
        {
            Environment.SetEnvironmentVariable("PATH", poisonedPathDirectory + Path.PathSeparator + RemoveGlobalNpmBin(originalPath));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", "0");
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", artifactRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", GetSidecarEnvironmentRoot(environmentRoot));
            WriteOpenAICompatibleConfig(GetSidecarEnvironmentRoot(environmentRoot), provider.BaseUri);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", null);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", null);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", "1");

            var prompt = $"OCA fake provider reasoning timing proof {Guid.NewGuid():N}";
            provider.EmitReasoningForBodyContaining(prompt);
            await using var session = await OpenCodeRuntime.StartSessionAsync(
                new OpenCodeRuntimeConfiguration
                {
                    WorkspacePath = repoRoot,
                    PrivateSidecarStateRoot = GetSidecarEnvironmentRoot(environmentRoot),
                    PreferredModel = new OpenCodeModelSelection("test", "test-model"),
                },
                GetRuntimeStorageRoot(environmentRoot), cancellationToken: AggregateToken);
            _ = await AssertResolvedCustomOverrideSidecarAsync(artifactRoot, poisonedPathDirectory, environmentRoot, nameof(CustomSidecarArtifactNormalizesReasoningPartTimingFromFakeProvider), AggregateToken);

            await session.SubmitAsync(prompt, AggregateToken);
            await provider.WaitForRequestBodyAsync(body => body.Contains(prompt, StringComparison.Ordinal), _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactNormalizesReasoningPartTimingFromFakeProvider) + " stage", TimeSpan.FromSeconds(60)), cancellationToken: AggregateToken);
            await WaitUntilAsync(
                () => session.Messages.SelectMany(message => message.Parts).OfType<OpenCodeReasoningMessagePart>()
                    .Any(part => part.Text.Contains("artifact reasoning proof", StringComparison.Ordinal)
                        && part.StartedAt is not null
                        && part.CompletedAt is not null),
                _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactNormalizesReasoningPartTimingFromFakeProvider) + " stage", TimeSpan.FromSeconds(60)));
            await WaitUntilAsync(() => session.State == OpenCodeSessionState.Ready, _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactNormalizesReasoningPartTimingFromFakeProvider) + " stage", TimeSpan.FromSeconds(30)));

            var reasoning = Assert.Single(session.Messages.SelectMany(message => message.Parts).OfType<OpenCodeReasoningMessagePart>());
            Assert.Contains("artifact reasoning proof", reasoning.Text, StringComparison.Ordinal);
            Assert.NotNull(reasoning.StartedAt);
            Assert.NotNull(reasoning.CompletedAt);
            Assert.True(reasoning.CompletedAt >= reasoning.StartedAt);
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", originalPath);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", originalDevLaunch);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", originalAssetRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", originalUpstreamRoot);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", originalConfigContent);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", originalConfig);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", originalDisableProjectConfig);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", originalEnvironmentRoot);
            TryDeleteDirectory(poisonedPathDirectory);
            TryDeleteDirectory(environmentRoot);
        }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task CustomSidecarArtifactProvesExactTaskReceiptResumeIsolationAndPagination()
    {
        _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactProvesExactTaskReceiptResumeIsolationAndPagination), AggregateSmokeDeadline);
        var testName = nameof(CustomSidecarArtifactProvesExactTaskReceiptResumeIsolationAndPagination);
        var artifactRoot = GetRequiredArtifactRoot(testName);
        var workspace = CreateTemporaryWorkspace(testName);
        File.WriteAllText(Path.Combine(workspace, "artifact-task-proof.cs"), "internal sealed class ArtifactTaskProof;");
        var poisonedPathDirectory = CreatePoisonedOpencodeDirectory();
        var environmentRoot = CreateTemporaryEnvironmentRoot(testName);
        await using var provider = await OpenAICompatibleCaptureServer.StartAsync();
        var originalPath = Environment.GetEnvironmentVariable("PATH");
        var originalDevLaunch = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH");
        var originalAssetRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT");
        var originalUpstreamRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT");
        var originalConfigContent = Environment.GetEnvironmentVariable("OPENCODE_CONFIG_CONTENT");
        var originalConfig = Environment.GetEnvironmentVariable("OPENCODE_CONFIG");
        var originalDisableProjectConfig = Environment.GetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG");
        var originalEnvironmentRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT");
        OpenCodeSidecarLease? lease = null;
        IOpenCodeSession? session = null;
        HttpClient? authenticatedClient = null;
        TaskParityProviderScript? script = null;

        try
        {
            Environment.SetEnvironmentVariable("PATH", poisonedPathDirectory + Path.PathSeparator + RemoveGlobalNpmBin(originalPath));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", "0");
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", artifactRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", GetSidecarEnvironmentRoot(environmentRoot));
            WriteOpenAICompatibleConfig(GetSidecarEnvironmentRoot(environmentRoot), provider.BaseUri, buildSteps: 4);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", null);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", null);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", "1");

            _ = await AssertResolvedCustomOverrideSidecarAsync(artifactRoot, poisonedPathDirectory, environmentRoot, testName, AggregateToken);
            lease = await OpenCodeSharedSidecarLeaseManager.Shared.AcquireAsync(
                new OpenCodeSidecarLeaseRequest(
                    workspace,
                    "127.0.0.1",
                    0,
                    false,
                    SidecarEnvironmentRoot: GetSidecarEnvironmentRoot(environmentRoot)),
                AggregateToken);
            authenticatedClient = CreateSidecarHttpClient(lease.Endpoint, lease.Credentials, workspace);

            var freshParentPrompt = $"OCA_TASK_PARENT_FRESH_{Guid.NewGuid():N}";
            var freshChildPrompt = $"OCA_TASK_CHILD_FRESH_{Guid.NewGuid():N}";
            var resumeParentPrompt = $"OCA_TASK_PARENT_RESUME_{Guid.NewGuid():N}";
            var resumeChildPrompt = $"OCA_TASK_CHILD_RESUME_{Guid.NewGuid():N}";
            script = provider.ConfigureTaskParityProof(
                freshParentPrompt,
                freshChildPrompt,
                resumeParentPrompt,
                resumeChildPrompt);

            session = await OpenCodeRuntime.StartSessionAsync(
                new OpenCodeRuntimeConfiguration
                {
                    WorkspacePath = workspace,
                    PrivateSidecarStateRoot = GetSidecarEnvironmentRoot(environmentRoot),
                    CreateSessionOnStart = true,
                    RestoreLatestAutosaveOnStart = false,
                    SessionTitle = "Artifact task parity proof",
                    PreferredModel = new OpenCodeModelSelection("test", "test-model"),
                },
                GetRuntimeStorageRoot(environmentRoot), cancellationToken: AggregateToken);
            await RunPumpedTaskParityControlProofAsync(
                session,
                script ?? throw new InvalidOperationException("Task parity provider script was not configured."),
                authenticatedClient ?? throw new InvalidOperationException("Authenticated sidecar client was not created."),
                freshParentPrompt,
                resumeParentPrompt);
            await session.DisposeAsync();
            session = null;
            await AssertMessagePaginationWithoutActiveTaskAsync(
                authenticatedClient ?? throw new InvalidOperationException("Authenticated sidecar client was not created."),
                scenarioName: testName,
                AggregateToken);
        }
        finally
        {
            script?.ReleaseFreshChildToolFollowUp();
            script?.ReleaseResumeChildToolFollowUp();

            if (session is not null)
            {
                await session.DisposeAsync();
            }

            authenticatedClient?.Dispose();
            if (lease is not null)
            {
                await lease.DisposeAsync();
            }

            Environment.SetEnvironmentVariable("PATH", originalPath);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", originalDevLaunch);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", originalAssetRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", originalUpstreamRoot);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", originalConfigContent);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", originalConfig);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", originalDisableProjectConfig);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", originalEnvironmentRoot);
            TryDeleteDirectory(poisonedPathDirectory);
            TryDeleteDirectory(environmentRoot);
            TryDeleteDirectory(workspace);
        }
    }

    private async Task RunPumpedTaskParityControlProofAsync(
        IOpenCodeSession session,
        TaskParityProviderScript script,
        HttpClient sidecarClient,
        string freshParentPrompt,
        string resumeParentPrompt)
    {
        var lifecycleSession = Assert.IsAssignableFrom<IOpenCodeChildTaskLifecycleSession>(session);
        var activitySession = Assert.IsAssignableFrom<IOpenCodeChildTaskActivitySession>(session);
        using var scenarioCts = CancellationTokenSource.CreateLinkedTokenSource(AggregateToken);
        var uiReady = new TaskCompletionSource<PumpedTaskControlHost>(TaskCreationOptions.RunContinuationsAsynchronously);
        var uiShutdown = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var uiLifetime = _headless.Dispatch(
            async () =>
            {
                var control = new OpenCodeControl { Session = session };
                var window = new Window { Width = 900, Height = 700, Content = control };
                var host = new PumpedTaskControlHost(control);
                window.Show();
                await WaitForPumpedTaskControlLayoutAsync(AggregateToken);
                uiReady.TrySetResult(host);
                try
                {
                    await uiShutdown.Task;
                }
                finally
                {
                    await control.ResetAsync();
                    window.Close();
                }
            },
            AggregateToken);
        var host = await uiReady.Task.WaitAsync(_aggregateDeadline.Remaining(nameof(CustomSidecarArtifactProvesExactTaskReceiptResumeIsolationAndPagination) + " stage", TimeSpan.FromSeconds(30)), scenarioCts.Token);

        try
        {
            await session.SubmitAsync(freshParentPrompt, scenarioCts.Token);
            await script.WaitForFreshChildToolFollowUpAsync(_aggregateDeadline.Remaining(nameof(CustomSidecarArtifactProvesExactTaskReceiptResumeIsolationAndPagination) + " stage", TimeSpan.FromSeconds(45)));
            await WaitUntilAsync(
                () => lifecycleSession.ChildTaskLifecycles.Any(static lifecycle => lifecycle.IsFreshForegroundInvocation),
                _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactProvesExactTaskReceiptResumeIsolationAndPagination) + " stage", TimeSpan.FromSeconds(30)),
                () => DescribeSession(session));

            var freshLifecycle = Assert.Single(
                lifecycleSession.ChildTaskLifecycles,
                static lifecycle => lifecycle.IsFreshForegroundInvocation);
            var freshKey = new OpenCodeSessionBoundTaskKey(
                freshLifecycle.ParentSessionId,
                freshLifecycle.SourceMessageId,
                freshLifecycle.ToolCallId);
            var childSessionId = freshLifecycle.ChildSession.SessionId;
            Assert.False(string.IsNullOrWhiteSpace(childSessionId));
            Assert.Equal("general", freshLifecycle.OriginAgent, ignoreCase: true);
            Assert.False(freshLifecycle.OriginBackground);
            Assert.Equal(OpenCodeTaskInputClassification.Fresh, freshLifecycle.InputClassification);

            await WaitUntilAsync(
                () => activitySession.ChildTaskActivitySummaries.TryGetValue(freshKey, out var summary)
                    && summary.Kind is OpenCodeTaskActivitySummaryKind.Tool or OpenCodeTaskActivitySummaryKind.ToolCallCount,
                _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactProvesExactTaskReceiptResumeIsolationAndPagination) + " stage", TimeSpan.FromSeconds(45)),
                () => DescribeSession(session));

            var runningControlState = await ObservePumpedTaskControlStateAsync(
                host,
                freshKey,
                static state => state.HasSummary
                    && state.VisualItemHasSummary
                    && state.VisualSummaryVisible
                    && state.HasPositiveVisualBounds,
                TimeSpan.FromSeconds(10),
                scenarioCts.Token);
            var runningRuntimeSummary = activitySession.ChildTaskActivitySummaries.TryGetValue(freshKey, out var runningSummary)
                ? runningSummary
                : null;

            script.ReleaseFreshChildToolFollowUp();
            await WaitUntilAsync(
                () => session.State == OpenCodeSessionState.Ready,
                _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactProvesExactTaskReceiptResumeIsolationAndPagination) + " stage", TimeSpan.FromSeconds(45)),
                () => DescribeSession(session));
            await WaitUntilAsync(
                () => activitySession.ChildTaskActivitySummaries.TryGetValue(freshKey, out var summary)
                    && summary.Kind == OpenCodeTaskActivitySummaryKind.FinalSummary,
                _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactProvesExactTaskReceiptResumeIsolationAndPagination) + " stage", TimeSpan.FromSeconds(45)),
                () => DescribeSession(session));

            var freshSummary = activitySession.ChildTaskActivitySummaries[freshKey];
            Assert.Equal(1, freshSummary.ToolCallCount);
            Assert.True(freshSummary.Duration is null || freshSummary.Duration >= TimeSpan.Zero);
            await AssertPersistedToolCallsUniqueAndTerminalAsync(
                sidecarClient,
                childSessionId,
                expectedCount: 1,
                scenarioCts.Token);
            _ = await ObservePumpedTaskControlStateAsync(
                host,
                freshKey,
                static state => state.ProjectedItemSummaryKind == OpenCodeTaskActivitySummaryKind.FinalSummary,
                TimeSpan.FromSeconds(10),
                scenarioCts.Token);
            var expandedFinalTaskRow = await Dispatcher.UIThread.InvokeAsync(
                () => host.ExpandOwningWorkingRow(freshKey),
                DispatcherPriority.Background,
                scenarioCts.Token);
            Assert.True(expandedFinalTaskRow, "The completed Task projection was not reachable from its Working disclosure.");
            var finalControlState = await ObservePumpedTaskControlStateAsync(
                host,
                freshKey,
                static state => state.SummaryKind == OpenCodeTaskActivitySummaryKind.FinalSummary
                    && state.VisualItemSummaryKind == OpenCodeTaskActivitySummaryKind.FinalSummary
                    && state.VisualSummaryVisible
                    && state.HasPositiveVisualBounds,
                TimeSpan.FromSeconds(10),
                scenarioCts.Token);

            script.SetResumeTaskId(childSessionId);
            var resumedSubmission = session.SubmitAsync(resumeParentPrompt, scenarioCts.Token);
            await script.WaitForResumeChildToolFollowUpAsync(_aggregateDeadline.Remaining(nameof(CustomSidecarArtifactProvesExactTaskReceiptResumeIsolationAndPagination) + " stage", TimeSpan.FromSeconds(45)));
            await WaitUntilAsync(
                () => lifecycleSession.ChildTaskLifecycles.Any(lifecycle =>
                    !Equals(
                        new OpenCodeSessionBoundTaskKey(lifecycle.ParentSessionId, lifecycle.SourceMessageId, lifecycle.ToolCallId),
                        freshKey)
                    && lifecycle.InputClassification == OpenCodeTaskInputClassification.Supplied
                    && lifecycle.Status == OpenCodeToolStatus.Running),
                _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactProvesExactTaskReceiptResumeIsolationAndPagination) + " stage", TimeSpan.FromSeconds(45)),
                () => DescribeSession(session));
            var runningResumedLifecycle = Assert.Single(
                lifecycleSession.ChildTaskLifecycles,
                lifecycle => !Equals(
                    new OpenCodeSessionBoundTaskKey(lifecycle.ParentSessionId, lifecycle.SourceMessageId, lifecycle.ToolCallId),
                    freshKey)
                    && lifecycle.InputClassification == OpenCodeTaskInputClassification.Supplied);
            var resumedKey = new OpenCodeSessionBoundTaskKey(
                runningResumedLifecycle.ParentSessionId,
                runningResumedLifecycle.SourceMessageId,
                runningResumedLifecycle.ToolCallId);
            await WaitUntilAsync(
                () => activitySession.ChildTaskActivitySummaries.TryGetValue(resumedKey, out var summary)
                    && summary.Kind is OpenCodeTaskActivitySummaryKind.Tool or OpenCodeTaskActivitySummaryKind.ToolCallCount,
                _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactProvesExactTaskReceiptResumeIsolationAndPagination) + " stage", TimeSpan.FromSeconds(45)),
                () => DescribeSession(session));
            var runningResumedControlState = await ObservePumpedTaskControlStateAsync(
                host,
                resumedKey,
                static state => state.HasSummary
                    && state.VisualItemHasSummary
                    && state.VisualSummaryVisible,
                TimeSpan.FromSeconds(10),
                scenarioCts.Token);

            script.ReleaseResumeChildToolFollowUp();
            await resumedSubmission;
            await WaitUntilAsync(
                () => session.State == OpenCodeSessionState.Ready
                    && lifecycleSession.ChildTaskLifecycles.Any(lifecycle =>
                        lifecycle.Authority == OpenCodeTaskBindingAuthority.VerifiedCompletedReceipt
                        && Equals(
                            new OpenCodeSessionBoundTaskKey(lifecycle.ParentSessionId, lifecycle.SourceMessageId, lifecycle.ToolCallId),
                            freshKey)),
                _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactProvesExactTaskReceiptResumeIsolationAndPagination) + " stage", TimeSpan.FromSeconds(30)),
                () => DescribeSession(session));

            var resumedLifecycle = Assert.Single(
                lifecycleSession.ChildTaskLifecycles,
                lifecycle => !Equals(
                    new OpenCodeSessionBoundTaskKey(lifecycle.ParentSessionId, lifecycle.SourceMessageId, lifecycle.ToolCallId),
                    freshKey));
            Assert.Equal(childSessionId, resumedLifecycle.ChildSession.SessionId);
            Assert.NotEqual(OpenCodeTaskBindingAuthority.VerifiedCompletedReceipt, resumedLifecycle.Authority);
            Assert.Equal(OpenCodeTaskInputClassification.Supplied, resumedLifecycle.InputClassification);
            await WaitUntilAsync(
                () => activitySession.ChildTaskActivitySummaries.TryGetValue(resumedKey, out var summary)
                    && summary.Kind == OpenCodeTaskActivitySummaryKind.FinalSummary,
                _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactProvesExactTaskReceiptResumeIsolationAndPagination) + " stage", TimeSpan.FromSeconds(45)),
                () => DescribeSession(session));
            var resumedSummary = activitySession.ChildTaskActivitySummaries[resumedKey];
            Assert.Equal(1, resumedSummary.ToolCallCount);
            Assert.True(resumedSummary.Duration is null || resumedSummary.Duration >= TimeSpan.Zero);
            await AssertPersistedToolCallsUniqueAndTerminalAsync(
                sidecarClient,
                childSessionId,
                expectedCount: 2,
                scenarioCts.Token);
            Assert.Equal(freshSummary, activitySession.ChildTaskActivitySummaries[freshKey]);
            _ = await ObservePumpedTaskControlStateAsync(
                host,
                resumedKey,
                static state => state.ProjectedItemSummaryKind == OpenCodeTaskActivitySummaryKind.FinalSummary,
                TimeSpan.FromSeconds(10),
                scenarioCts.Token);
            var expandedResumedTaskRow = await Dispatcher.UIThread.InvokeAsync(
                () => host.ExpandOwningWorkingRow(resumedKey),
                DispatcherPriority.Background,
                scenarioCts.Token);
            Assert.True(expandedResumedTaskRow, "The completed resumed Task projection was not reachable from its Working disclosure.");
            var resumedControlState = await ObservePumpedTaskControlStateAsync(
                host,
                resumedKey,
                static state => state.HasSummary
                    && state.SummaryKind == OpenCodeTaskActivitySummaryKind.FinalSummary
                    && state.VisualSummaryVisible,
                TimeSpan.FromSeconds(10),
                scenarioCts.Token);
            var receiptControlState = await ObservePumpedTaskControlStateAsync(
                host,
                freshKey,
                static state => state.Authority == OpenCodeTaskBindingAuthority.VerifiedCompletedReceipt
                    && state.SummaryKind == OpenCodeTaskActivitySummaryKind.FinalSummary
                    && state.ProjectedItemSummaryKind == OpenCodeTaskActivitySummaryKind.FinalSummary,
                TimeSpan.FromSeconds(10),
                scenarioCts.Token);

            Assert.True(
                runningRuntimeSummary is { Kind: OpenCodeTaskActivitySummaryKind.Tool or OpenCodeTaskActivitySummaryKind.ToolCallCount },
                $"Runtime did not publish a running Task summary. RunningControl={runningControlState}; FinalControl={finalControlState}; ResumedControl={resumedControlState}; {DescribeSession(session)}");
            Assert.True(
                runningControlState.HasSummary
                && runningControlState.CanNavigate
                && runningControlState.VisualSummaryVisible
                && runningControlState.VisibleSummary.StartsWith("↳ ", StringComparison.Ordinal),
                $"Control did not render the running Task secondary line. {runningControlState}");
            Assert.Equal(1, runningControlState.StartedCount);
            Assert.True(runningControlState.EventsOnUiThread);
            Assert.True(
                finalControlState.HasSummary
                && finalControlState.VisualSummaryVisible
                && finalControlState.VisibleSummary.Contains("1 toolcall", StringComparison.Ordinal)
                && (freshSummary.Duration is null || finalControlState.VisibleSummary.Contains('·', StringComparison.Ordinal)),
                $"Control did not render the completed Task secondary line. {finalControlState}");
            Assert.Equal(1, finalControlState.FinishedCount);
            Assert.True(finalControlState.EventsOnUiThread);
            Assert.False(receiptControlState.CanNavigate);
            Assert.Equal(string.Empty, receiptControlState.ChildSessionId);
            Assert.Equal(finalControlState.ProjectedSummary, receiptControlState.ProjectedSummary);
            Assert.True(
                runningResumedControlState.VisibleSummary.StartsWith("↳ ", StringComparison.Ordinal),
                $"Control did not render the running resumed Task secondary line. {runningResumedControlState}");
            Assert.True(
                resumedControlState.VisibleSummary.Contains("1 toolcall", StringComparison.Ordinal)
                && (resumedSummary.Duration is null || resumedControlState.VisibleSummary.Contains('·', StringComparison.Ordinal)),
                $"Control did not render the completed resumed Task secondary line. {resumedControlState}");
            Assert.Equal(0, resumedControlState.StartedCount);
            Assert.Equal(0, resumedControlState.FinishedCount);
        }
        finally
        {
            script.ReleaseFreshChildToolFollowUp();
            script.ReleaseResumeChildToolFollowUp();
            uiShutdown.TrySetResult();
            await uiLifetime.WaitAsync(_aggregateDeadline.Remaining(nameof(CustomSidecarArtifactProvesExactTaskReceiptResumeIsolationAndPagination) + " stage", TimeSpan.FromSeconds(30)));
        }
    }

    private static async Task<PumpedTaskControlState> ObservePumpedTaskControlStateAsync(
        PumpedTaskControlHost host,
        OpenCodeSessionBoundTaskKey key,
        Func<PumpedTaskControlState, bool> predicate,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var deadline = DateTime.UtcNow + timeout;
        PumpedTaskControlState state;
        do
        {
            await WaitForPumpedTaskControlLayoutAsync(cancellationToken);
            state = await Dispatcher.UIThread.InvokeAsync(
                () => host.ReadState(key),
                DispatcherPriority.Background,
                cancellationToken);
            if (predicate(state))
            {
                return state;
            }

            await Task.Delay(50, cancellationToken);
        }
        while (DateTime.UtcNow < deadline);

        return state;
    }

    private static async Task WaitForPumpedTaskControlLayoutAsync(CancellationToken cancellationToken)
    {
        for (var index = 0; index < 4; index++)
        {
            await Dispatcher.UIThread.InvokeAsync(
                static () => { },
                DispatcherPriority.Render,
                cancellationToken);
            await Dispatcher.UIThread.InvokeAsync(
                static () => { },
                DispatcherPriority.Background,
                cancellationToken);
        }
    }

    private sealed record PumpedTaskControlState(
        bool HasTask,
        OpenCodeTaskInputClassification? InputClassification,
        OpenCodeToolStatus? Status,
        OpenCodeTaskBindingAuthority? Authority,
        string ChildSessionId,
        bool CanNavigate,
        bool HasSummary,
        OpenCodeTaskActivitySummaryKind? SummaryKind,
        string ProjectedHeader,
        string ProjectedReplacementKind,
        bool ProjectedItemHasSummary,
        OpenCodeTaskActivitySummaryKind? ProjectedItemSummaryKind,
        string ProjectedSummary,
        string VisualHeader,
        string VisualReplacementKind,
        bool VisualItemHasSummary,
        OpenCodeTaskActivitySummaryKind? VisualItemSummaryKind,
        string VisibleSummary,
        bool VisualSummaryVisible,
        bool HasPositiveVisualBounds,
        int StartedCount,
        int FinishedCount,
        bool EventsOnUiThread);

    private sealed class PumpedTaskControlHost
    {
        private readonly Dictionary<OpenCodeSessionBoundTaskKey, int> _startedCounts = [];
        private readonly Dictionary<OpenCodeSessionBoundTaskKey, int> _finishedCounts = [];
        private bool _eventsOnUiThread = true;

        public PumpedTaskControlHost(OpenCodeControl control)
        {
            Control = control;
            control.TaskStarted += (_, args) =>
            {
                _eventsOnUiThread &= Dispatcher.UIThread.CheckAccess();
                _startedCounts[args.Task.TaskKey] = GetCount(_startedCounts, args.Task.TaskKey) + 1;
            };
            control.TaskFinished += (_, args) =>
            {
                _eventsOnUiThread &= Dispatcher.UIThread.CheckAccess();
                _finishedCounts[args.Task.TaskKey] = GetCount(_finishedCounts, args.Task.TaskKey) + 1;
            };
        }

        public OpenCodeControl Control { get; }

        public PumpedTaskControlState ReadState(OpenCodeSessionBoundTaskKey key)
        {
            Control.UpdateLayout();
            var task = Control.SessionBoundTasks.SingleOrDefault(candidate => candidate.TaskKey == key);
            var projectedTool = FindProjectedTaskTool(Control.DataContext, key);
            var projectedActivity = projectedTool?.GetType().GetProperty("ActivitySummary")?.GetValue(projectedTool) as OpenCodeTaskActivitySummary;
            var secondary = Control.GetVisualDescendants()
                .OfType<TextBlock>()
                .Where(block => block.Classes.Contains("toolActivityText") && VisualBelongsToTask(block, key))
                .SingleOrDefault();
            var visualTool = secondary?.DataContext?.GetType().GetProperty("Tool")?.GetValue(secondary.DataContext);
            var visualActivity = visualTool?.GetType().GetProperty("ActivitySummary")?.GetValue(visualTool) as OpenCodeTaskActivitySummary;
            return new PumpedTaskControlState(
                task is not null,
                task?.InputClassification,
                task?.Status,
                task?.Authority,
                task?.ChildSession.SessionId ?? string.Empty,
                task?.CanNavigate == true,
                task?.ActivitySummary is not null,
                task?.ActivitySummary?.Kind,
                projectedTool?.GetType().GetProperty("Header")?.GetValue(projectedTool)?.ToString() ?? string.Empty,
                projectedTool?.GetType().GetProperty("ReplacementKind")?.GetValue(projectedTool)?.ToString() ?? string.Empty,
                projectedTool?.GetType().GetProperty("HasActivitySummary")?.GetValue(projectedTool) as bool? == true,
                projectedActivity?.Kind,
                projectedTool?.GetType().GetProperty("ActivitySummaryText")?.GetValue(projectedTool)?.ToString() ?? string.Empty,
                visualTool?.GetType().GetProperty("Header")?.GetValue(visualTool)?.ToString() ?? string.Empty,
                visualTool?.GetType().GetProperty("ReplacementKind")?.GetValue(visualTool)?.ToString() ?? string.Empty,
                visualTool?.GetType().GetProperty("HasActivitySummary")?.GetValue(visualTool) as bool? == true,
                visualActivity?.Kind,
                secondary?.Text ?? string.Empty,
                secondary is not null && IsEffectivelyVisible(secondary),
                secondary is not null && secondary.Bounds.Width > 0 && secondary.Bounds.Height > 0,
                GetCount(_startedCounts, key),
                GetCount(_finishedCounts, key),
                _eventsOnUiThread && Dispatcher.UIThread.CheckAccess());
        }

        public bool ExpandOwningWorkingRow(OpenCodeSessionBoundTaskKey key)
        {
            foreach (var button in Control.GetVisualDescendants().OfType<Button>()
                         .Where(static button => button.Name == "WorkingDetailToggleButton"))
            {
                var working = button.CommandParameter;
                var messages = working?.GetType().GetProperty("Messages")?.GetValue(working) as System.Collections.IEnumerable;
                if (FindTaskToolInMessages(messages, key) is null)
                {
                    continue;
                }

                if (working?.GetType().GetProperty("IsExpanded")?.GetValue(working) as bool? != true)
                {
                    button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                }

                return true;
            }

            return FindProjectedTaskTool(Control.DataContext, key) is not null;
        }

        private static object? FindProjectedTaskTool(object? viewModel, OpenCodeSessionBoundTaskKey key)
        {
            var messages = viewModel?.GetType().GetProperty("Messages")?.GetValue(viewModel) as System.Collections.IEnumerable;
            return FindTaskToolInMessages(messages, key);
        }

        private static object? FindTaskToolInMessages(
            System.Collections.IEnumerable? messages,
            OpenCodeSessionBoundTaskKey key)
        {
            if (messages is null)
            {
                return null;
            }

            foreach (var message in messages)
            {
                var blocks = message?.GetType().GetProperty("Blocks")?.GetValue(message) as System.Collections.IEnumerable;
                if (blocks is null)
                {
                    continue;
                }

                foreach (var block in blocks)
                {
                    var tool = block?.GetType().GetProperty("Tool")?.GetValue(block);
                    if (tool is not null
                        && string.Equals(tool.GetType().GetProperty("MessageId")?.GetValue(tool)?.ToString(), key.SourceMessageId, StringComparison.Ordinal)
                        && string.Equals(tool.GetType().GetProperty("CallId")?.GetValue(tool)?.ToString(), key.ToolCallId, StringComparison.Ordinal))
                    {
                        return tool;
                    }

                    var working = block?.GetType().GetProperty("Working")?.GetValue(block);
                    var nestedMessages = working?.GetType().GetProperty("Messages")?.GetValue(working) as System.Collections.IEnumerable;
                    var nestedTool = FindTaskToolInMessages(nestedMessages, key);
                    if (nestedTool is not null)
                    {
                        return nestedTool;
                    }
                }
            }

            return null;
        }

        private static bool VisualBelongsToTask(Control control, OpenCodeSessionBoundTaskKey key)
        {
            var block = control.DataContext;
            var tool = block?.GetType().GetProperty("Tool")?.GetValue(block);
            return tool is not null
                && string.Equals(tool.GetType().GetProperty("MessageId")?.GetValue(tool)?.ToString(), key.SourceMessageId, StringComparison.Ordinal)
                && string.Equals(tool.GetType().GetProperty("CallId")?.GetValue(tool)?.ToString(), key.ToolCallId, StringComparison.Ordinal);
        }

        private static int GetCount(
            IReadOnlyDictionary<OpenCodeSessionBoundTaskKey, int> counts,
            OpenCodeSessionBoundTaskKey key)
        {
            return counts.TryGetValue(key, out var count) ? count : 0;
        }
    }

    private static bool IsEffectivelyVisible(Control control)
    {
        return control.IsVisible
            && control.GetVisualAncestors().OfType<Control>().All(static ancestor => ancestor.IsVisible);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task CustomSidecarArtifactCanStartCreateStreamAndCancelWithFakeProvider()
    {
        _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactCanStartCreateStreamAndCancelWithFakeProvider), AggregateSmokeDeadline);
        var artifactRoot = GetRequiredArtifactRoot(nameof(CustomSidecarArtifactCanStartCreateStreamAndCancelWithFakeProvider));

        var repoRoot = FindRepoRoot();
        var poisonedPathDirectory = CreatePoisonedOpencodeDirectory();
        var environmentRoot = CreateTemporaryEnvironmentRoot(nameof(CustomSidecarArtifactCanStartCreateStreamAndCancelWithFakeProvider));
        await using var provider = await OpenAICompatibleCaptureServer.StartAsync();
        var originalPath = Environment.GetEnvironmentVariable("PATH");
        var originalDevLaunch = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH");
        var originalAssetRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT");
        var originalUpstreamRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT");
        var originalConfigContent = Environment.GetEnvironmentVariable("OPENCODE_CONFIG_CONTENT");
        var originalConfig = Environment.GetEnvironmentVariable("OPENCODE_CONFIG");
        var originalDisableProjectConfig = Environment.GetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG");
        var originalEnvironmentRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT");

        try
        {
            Environment.SetEnvironmentVariable("PATH", poisonedPathDirectory + Path.PathSeparator + RemoveGlobalNpmBin(originalPath));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", "0");
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", artifactRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", GetSidecarEnvironmentRoot(environmentRoot));
            WriteOpenAICompatibleConfig(GetSidecarEnvironmentRoot(environmentRoot), provider.BaseUri);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", null);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", null);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", "1");

            var configuration = new OpenCodeRuntimeConfiguration
            {
                WorkspacePath = repoRoot,
                PrivateSidecarStateRoot = GetSidecarEnvironmentRoot(environmentRoot),
                PreferredModel = new OpenCodeModelSelection("test", "test-model"),
            };

            await using var session = await OpenCodeRuntime.StartSessionAsync(configuration, GetRuntimeStorageRoot(environmentRoot), cancellationToken: AggregateToken);
            var resolvedSidecar = await AssertResolvedCustomOverrideSidecarAsync(artifactRoot, poisonedPathDirectory, environmentRoot, nameof(CustomSidecarArtifactCanStartCreateStreamAndCancelWithFakeProvider), AggregateToken);
            var changeCount = 0;
            session.Changed += (_, _) => Interlocked.Increment(ref changeCount);

            Assert.True(string.IsNullOrWhiteSpace(session.SessionId));
            Assert.Equal(OpenCodeSessionState.Ready, session.State);
            Assert.Equal("Runtime ready", session.StatusText);
            Assert.NotNull(resolvedSidecar);

            var firstPrompt = $"OCA fake provider ready proof {Guid.NewGuid():N}";
            await session.SubmitAsync(firstPrompt, AggregateToken);

            Assert.False(string.IsNullOrWhiteSpace(session.SessionId));

            await provider.WaitForRequestBodyAsync(
                body => body.Contains(firstPrompt, StringComparison.Ordinal),
                _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactCanStartCreateStreamAndCancelWithFakeProvider) + " stage", TimeSpan.FromSeconds(60)), cancellationToken: AggregateToken);

            await WaitUntilAsync(
                () => session.State is OpenCodeSessionState.Running or OpenCodeSessionState.WaitingForTool or OpenCodeSessionState.WaitingForApproval,
                _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactCanStartCreateStreamAndCancelWithFakeProvider) + " stage", TimeSpan.FromSeconds(30)));

            await WaitUntilAsync(
                () => session.Messages.Any(message =>
                    message.Role == OpenCodeMessageRole.Assistant
                    && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => !string.IsNullOrWhiteSpace(part.Text))),
                _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactCanStartCreateStreamAndCancelWithFakeProvider) + " stage", TimeSpan.FromSeconds(60)));

            await WaitUntilAsync(
                () => session.State == OpenCodeSessionState.Ready,
                _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactCanStartCreateStreamAndCancelWithFakeProvider) + " stage", TimeSpan.FromSeconds(30)),
                () => $"State={session.State}; Status={session.StatusText}; LastError={session.LastError ?? "<none>"}; Regions={((IOpenCodeTranscriptHistorySession)session).TranscriptBaseline.Regions.Count}; Messages={session.Messages.Count}");

            foreach (var action in new[] { OpenCodeRuntimeActionKind.Share, OpenCodeRuntimeActionKind.Unshare })
            {
                Assert.DoesNotContain(session.Capabilities.RuntimeActions, option => option.Kind == action);
                await Assert.ThrowsAsync<NotSupportedException>(() =>
                    ((IOpenCodeRuntimeActionSession)session).ExecuteRuntimeActionAsync(action, AggregateToken));
            }

            var forkSourceMessage = session.Messages.Last(message => message.Role == OpenCodeMessageRole.User);
            var forkResult = await ((IOpenCodeRuntimeActionSession)session).ExecuteRuntimeActionAsync(
                new OpenCodeRuntimeActionInvocation(OpenCodeRuntimeActionKind.Fork)
                {
                    SourceMessageId = forkSourceMessage.Id,
                });
            Assert.NotNull(forkResult.SessionReference);
            Assert.False(string.IsNullOrWhiteSpace(forkResult.SessionReference.SessionId));
            Assert.Equal(session.SessionId, forkResult.SessionReference.ParentSessionId);
            Assert.Equal(forkSourceMessage.Id, forkResult.SessionReference.SourceMessageId);

            var cancelPrompt = $"OCA fake provider cancel proof {Guid.NewGuid():N}";
            provider.DelayChatCompletionForBodyContaining(cancelPrompt, TimeSpan.FromSeconds(5));

            await session.SubmitAsync(cancelPrompt, AggregateToken);

            await provider.WaitForRequestBodyAsync(
                body => body.Contains(cancelPrompt, StringComparison.Ordinal),
                _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactCanStartCreateStreamAndCancelWithFakeProvider) + " stage", TimeSpan.FromSeconds(60)), cancellationToken: AggregateToken);

            await WaitUntilAsync(
                () => session.State is OpenCodeSessionState.Running or OpenCodeSessionState.WaitingForTool or OpenCodeSessionState.WaitingForApproval,
                _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactCanStartCreateStreamAndCancelWithFakeProvider) + " stage", TimeSpan.FromSeconds(30)));

            await session.CancelAsync();

            await WaitUntilAsync(
                () => session.State == OpenCodeSessionState.Ready,
                _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactCanStartCreateStreamAndCancelWithFakeProvider) + " stage", TimeSpan.FromSeconds(60)),
                () => $"State={session.State}; Status={session.StatusText}; LastError={session.LastError ?? "<none>"}; Messages={session.Messages.Count}");

            Assert.True(changeCount > 0);
            Assert.NotEmpty(session.Messages);
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", originalPath);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", originalDevLaunch);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", originalAssetRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", originalUpstreamRoot);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", originalConfigContent);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", originalConfig);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", originalDisableProjectConfig);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", originalEnvironmentRoot);

            try
            {
                Directory.Delete(poisonedPathDirectory, recursive: true);
            }
            catch
            {
            }

            TryDeleteDirectory(environmentRoot);

        }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task CustomSidecarArtifactStopsFourExternalReadsAndAdvancesLaterRequests()
    {
        _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactStopsFourExternalReadsAndAdvancesLaterRequests), AggregateSmokeDeadline);
        var artifactRoot = GetRequiredArtifactRoot(nameof(CustomSidecarArtifactStopsFourExternalReadsAndAdvancesLaterRequests));
        var workspace = CreateTemporaryWorkspace(nameof(CustomSidecarArtifactStopsFourExternalReadsAndAdvancesLaterRequests));
        var externalRoot = CreateTemporaryWorkspace(nameof(CustomSidecarArtifactStopsFourExternalReadsAndAdvancesLaterRequests) + "-external");
        var stopPaths = Enumerable.Range(1, 4)
            .Select(index => Path.Combine(externalRoot, $"stop-target-{index}.txt"))
            .ToArray();
        var advancePaths = Enumerable.Range(1, 2)
            .Select(index => Path.Combine(externalRoot, $"advance-target-{index}.txt"))
            .ToArray();
        var stopSentinels = stopPaths.Select((path, index) => $"STOP_EXECUTION_SENTINEL_{index + 1}_{Guid.NewGuid():N}").ToArray();
        var advanceSentinels = advancePaths.Select((path, index) => $"ADVANCE_EXECUTION_SENTINEL_{index + 1}_{Guid.NewGuid():N}").ToArray();
        for (var index = 0; index < stopPaths.Length; index++)
        {
            File.WriteAllText(stopPaths[index], stopSentinels[index]);
        }
        for (var index = 0; index < advancePaths.Length; index++)
        {
            File.WriteAllText(advancePaths[index], advanceSentinels[index]);
        }

        var poisonedPathDirectory = CreatePoisonedOpencodeDirectory();
        var environmentRoot = CreateTemporaryEnvironmentRoot(nameof(CustomSidecarArtifactStopsFourExternalReadsAndAdvancesLaterRequests));
        await using var provider = await OpenAICompatibleCaptureServer.StartAsync();
        var stopPrompt = $"OCA four external reads stop proof {Guid.NewGuid():N}";
        var advancePrompt = $"OCA two external reads advancement proof {Guid.NewGuid():N}";
        provider.ConfigureReadPermissionProof(stopPrompt, advancePrompt, stopPaths, advancePaths);
        var originalPath = Environment.GetEnvironmentVariable("PATH");
        var originalDevLaunch = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH");
        var originalAssetRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT");
        var originalUpstreamRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT");
        var originalConfigContent = Environment.GetEnvironmentVariable("OPENCODE_CONFIG_CONTENT");
        var originalConfig = Environment.GetEnvironmentVariable("OPENCODE_CONFIG");
        var originalDisableProjectConfig = Environment.GetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG");
        var originalEnvironmentRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT");

        try
        {
            Environment.SetEnvironmentVariable("PATH", poisonedPathDirectory + Path.PathSeparator + RemoveGlobalNpmBin(originalPath));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", "0");
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", artifactRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", GetSidecarEnvironmentRoot(environmentRoot));
            WriteOpenAICompatibleConfig(GetSidecarEnvironmentRoot(environmentRoot), provider.BaseUri);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", null);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", null);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", "1");

            await using var session = await OpenCodeRuntime.StartSessionAsync(new OpenCodeRuntimeConfiguration
            {
                WorkspacePath = workspace,
                PrivateSidecarStateRoot = GetSidecarEnvironmentRoot(environmentRoot),
                RestoreLatestAutosaveOnStart = false,
                PreferredModel = new OpenCodeModelSelection("test", "test-model"),
            }, GetRuntimeStorageRoot(environmentRoot), cancellationToken: AggregateToken);
            var runtime = Assert.IsType<OpenCodeRuntimeSession>(session);

            await session.SubmitAsync(stopPrompt, AggregateToken);
            await provider.WaitForRequestBodyAsync(
                body => body.Contains(stopPrompt, StringComparison.Ordinal),
                _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactStopsFourExternalReadsAndAdvancesLaterRequests) + " four-read provider", TimeSpan.FromSeconds(60)),
                AggregateToken);
            await WaitUntilAsync(
                () => session.PendingApproval is not null
                      && session.ToolActivities.Count(activity => activity.ToolName == "read") == 4,
                _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactStopsFourExternalReadsAndAdvancesLaterRequests) + " four pending", TimeSpan.FromSeconds(30)),
                () => DescribeSession(session));

            Assert.NotNull(session.PendingApproval);
            Assert.Equal(4, GetAuthoritativeInteractionRevisionCount(runtime));
            Assert.DoesNotContain(stopSentinels, sentinel => SessionContainsToolOutput(session, sentinel));

            await session.CancelAsync();
            await WaitUntilAsync(
                () => session.PendingApproval is null
                      && session.PendingQuestion is null
                      && session.ToolActivities.Count(activity => activity.ToolName == "read") == 4
                      && session.ToolActivities.Where(activity => activity.ToolName == "read")
                          .All(activity => activity.Status is OpenCodeToolStatus.Completed or OpenCodeToolStatus.Error),
                _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactStopsFourExternalReadsAndAdvancesLaterRequests) + " stopped", TimeSpan.FromSeconds(60)),
                () => DescribeSession(session));
            Assert.DoesNotContain(stopSentinels, sentinel => SessionContainsToolOutput(session, sentinel));

            await session.SubmitAsync(advancePrompt, AggregateToken);
            await provider.WaitForRequestBodyAsync(
                body => body.Contains(advancePrompt, StringComparison.Ordinal),
                _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactStopsFourExternalReadsAndAdvancesLaterRequests) + " advancement provider", TimeSpan.FromSeconds(60)),
                AggregateToken);
            await WaitUntilAsync(
                () => session.PendingApproval is not null
                      && GetAuthoritativeInteractionRevisionCount(runtime) == 2,
                _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactStopsFourExternalReadsAndAdvancesLaterRequests) + " two pending", TimeSpan.FromSeconds(30)),
                () => DescribeSession(session));
            var firstRequestId = session.PendingApproval!.RequestId;
            var approvedReadIndex = Enumerable.Range(0, advanceSentinels.Length)
                .Single(index => session.PendingApproval.ToolCallId == $"call_oca_read_advance_{index + 1}");

            await session.RespondToApprovalAsync(
                new OpenCodeApprovalDecision(firstRequestId, OpenCodeApprovalReply.Once),
                AggregateToken);

            Assert.NotNull(session.PendingApproval);
            Assert.NotEqual(firstRequestId, session.PendingApproval!.RequestId);
            await WaitUntilAsync(
                () => SessionContainsToolOutput(session, advanceSentinels[approvedReadIndex]),
                _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactStopsFourExternalReadsAndAdvancesLaterRequests) + " approved read", TimeSpan.FromSeconds(30)),
                () => DescribeSession(session));
            Assert.DoesNotContain(stopSentinels, sentinel => SessionContainsToolOutput(session, sentinel));
            Assert.DoesNotContain(advanceSentinels.Where((_, index) => index != approvedReadIndex),
                sentinel => SessionContainsToolOutput(session, sentinel));
            await session.CancelAsync();
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", originalPath);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", originalDevLaunch);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", originalAssetRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", originalUpstreamRoot);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", originalConfigContent);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", originalConfig);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", originalDisableProjectConfig);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", originalEnvironmentRoot);
            TryDeleteDirectory(poisonedPathDirectory);
            TryDeleteDirectory(workspace);
            TryDeleteDirectory(externalRoot);
            TryDeleteDirectory(environmentRoot);
        }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task CustomSidecarArtifactRejectsFourExternalReadsAndAdmitsSameSessionSuccessor()
    {
        _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactRejectsFourExternalReadsAndAdmitsSameSessionSuccessor), AggregateSmokeDeadline);
        var artifactRoot = GetRequiredArtifactRoot(nameof(CustomSidecarArtifactRejectsFourExternalReadsAndAdmitsSameSessionSuccessor));
        var workspace = CreateTemporaryWorkspace(nameof(CustomSidecarArtifactRejectsFourExternalReadsAndAdmitsSameSessionSuccessor));
        var externalRoot = CreateTemporaryWorkspace(nameof(CustomSidecarArtifactRejectsFourExternalReadsAndAdmitsSameSessionSuccessor) + "-external");
        var readPaths = Enumerable.Range(1, 4)
            .Select(index => Path.Combine(externalRoot, $"reject-target-{index}.txt"))
            .ToArray();
        var sentinels = readPaths.Select((path, index) => $"REJECT_EXECUTION_SENTINEL_{index + 1}_{Guid.NewGuid():N}").ToArray();
        for (var index = 0; index < readPaths.Length; index++)
        {
            File.WriteAllText(readPaths[index], sentinels[index]);
        }

        var poisonedPathDirectory = CreatePoisonedOpencodeDirectory();
        var environmentRoot = CreateTemporaryEnvironmentRoot(nameof(CustomSidecarArtifactRejectsFourExternalReadsAndAdmitsSameSessionSuccessor));
        await using var provider = await OpenAICompatibleCaptureServer.StartAsync();
        var rejectPrompt = $"OCA four external reads reject proof {Guid.NewGuid():N}";
        var successorPrompt = $"OCA same-session successor proof {Guid.NewGuid():N}";
        provider.ConfigureReadPermissionProof(rejectPrompt, successorPrompt, readPaths, Array.Empty<string>());
        var originalPath = Environment.GetEnvironmentVariable("PATH");
        var originalDevLaunch = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH");
        var originalAssetRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT");
        var originalUpstreamRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT");
        var originalConfigContent = Environment.GetEnvironmentVariable("OPENCODE_CONFIG_CONTENT");
        var originalConfig = Environment.GetEnvironmentVariable("OPENCODE_CONFIG");
        var originalDisableProjectConfig = Environment.GetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG");
        var originalEnvironmentRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT");

        try
        {
            Environment.SetEnvironmentVariable("PATH", poisonedPathDirectory + Path.PathSeparator + RemoveGlobalNpmBin(originalPath));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", "0");
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", artifactRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", GetSidecarEnvironmentRoot(environmentRoot));
            WriteOpenAICompatibleConfig(GetSidecarEnvironmentRoot(environmentRoot), provider.BaseUri);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", null);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", null);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", "1");

            await using var session = await OpenCodeRuntime.StartSessionAsync(new OpenCodeRuntimeConfiguration
            {
                WorkspacePath = workspace,
                PrivateSidecarStateRoot = GetSidecarEnvironmentRoot(environmentRoot),
                RestoreLatestAutosaveOnStart = false,
                PreferredModel = new OpenCodeModelSelection("test", "test-model"),
            }, GetRuntimeStorageRoot(environmentRoot), cancellationToken: AggregateToken);
            var runtime = Assert.IsType<OpenCodeRuntimeSession>(session);

            await session.SubmitAsync(rejectPrompt, AggregateToken);
            await provider.WaitForRequestBodyAsync(
                body => body.Contains(rejectPrompt, StringComparison.Ordinal),
                _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactRejectsFourExternalReadsAndAdmitsSameSessionSuccessor) + " four-read provider", TimeSpan.FromSeconds(60)),
                AggregateToken);
            await WaitUntilAsync(
                () => session.PendingApproval is not null
                      && session.ToolActivities.Count(activity => activity.ToolName == "read") == 4,
                _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactRejectsFourExternalReadsAndAdmitsSameSessionSuccessor) + " four pending", TimeSpan.FromSeconds(30)),
                () => DescribeSession(session));

            var firstRequestId = session.PendingApproval!.RequestId;
            // Tool execution is concurrent: the exposed first request need not
            // belong to the provider's first array entry. Follow its exact call.
            var approvedReadIndex = Enumerable.Range(0, sentinels.Length)
                .Single(index => session.PendingApproval.ToolCallId == $"call_oca_read_stop_{index + 1}");
            var unapprovedSentinels = sentinels.Where((_, index) => index != approvedReadIndex).ToArray();
            Assert.Equal(4, GetAuthoritativeInteractionRevisionCount(runtime));
            Assert.DoesNotContain(sentinels, sentinel => SessionContainsToolOutput(session, sentinel));

            await session.RespondToApprovalAsync(
                new OpenCodeApprovalDecision(firstRequestId, OpenCodeApprovalReply.Once),
                AggregateToken);

            Assert.NotNull(session.PendingApproval);
            Assert.NotEqual(firstRequestId, session.PendingApproval!.RequestId);
            await WaitUntilAsync(
                () => GetAuthoritativeInteractionRevisionCount(runtime) == 3
                      && SessionContainsToolOutput(session, sentinels[approvedReadIndex]),
                _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactRejectsFourExternalReadsAndAdmitsSameSessionSuccessor) + " approved read", TimeSpan.FromSeconds(30)),
                () => DescribeSession(session));
            Assert.DoesNotContain(unapprovedSentinels, sentinel => SessionContainsToolOutput(session, sentinel));

            var rejectedRequestId = session.PendingApproval.RequestId;
            await session.RespondToApprovalAsync(
                new OpenCodeApprovalDecision(rejectedRequestId, OpenCodeApprovalReply.Reject),
                AggregateToken);

            await WaitUntilAsync(
                () => session.PendingApproval is null
                      && session.PendingQuestion is null
                      && session.State == OpenCodeSessionState.Ready
                      && GetAuthoritativeInteractionRevisionCount(runtime) == 0
                      && session.ToolActivities.Count(activity => activity.ToolName == "read" && activity.Status == OpenCodeToolStatus.Completed) == 1
                      && session.ToolActivities.Count(activity => activity.ToolName == "read" && activity.Status == OpenCodeToolStatus.Error) == 3,
                _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactRejectsFourExternalReadsAndAdmitsSameSessionSuccessor) + " rejected terminal", TimeSpan.FromSeconds(60)),
                () => DescribeSession(session));
            Assert.Equal(0, GetAuthoritativeInteractionRevisionCount(runtime));
            Assert.Contains(session.Messages, message => message.Metadata.FinishReason == "stop");
            Assert.DoesNotContain(unapprovedSentinels, sentinel => SessionContainsToolOutput(session, sentinel));

            await session.SubmitAsync(successorPrompt, AggregateToken);
            await provider.WaitForRequestBodyAsync(
                body => body.Contains(successorPrompt, StringComparison.Ordinal),
                _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactRejectsFourExternalReadsAndAdmitsSameSessionSuccessor) + " successor provider", TimeSpan.FromSeconds(60)),
                AggregateToken);
            await WaitUntilAsync(
                () => session.State == OpenCodeSessionState.Ready
                      && session.Messages.Any(message => message.Parts.OfType<OpenCodeTextMessagePart>()
                          .Any(part => part.Text.Contains("provider proof reply", StringComparison.Ordinal))),
                _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactRejectsFourExternalReadsAndAdmitsSameSessionSuccessor) + " successor terminal", TimeSpan.FromSeconds(60)),
                () => DescribeSession(session));
            Assert.DoesNotContain(unapprovedSentinels, sentinel => SessionContainsToolOutput(session, sentinel));
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", originalPath);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", originalDevLaunch);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", originalAssetRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", originalUpstreamRoot);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", originalConfigContent);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", originalConfig);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", originalDisableProjectConfig);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", originalEnvironmentRoot);
            TryDeleteDirectory(poisonedPathDirectory);
            TryDeleteDirectory(workspace);
            TryDeleteDirectory(externalRoot);
            TryDeleteDirectory(environmentRoot);
        }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "RuntimeSidecar")]
    public Task CustomSidecarArtifactAcceptsActiveRunPromptFollowUpWithFakeProvider()
    {
        return RunActiveRunPromptFollowUpProofAsync(
            nameof(CustomSidecarArtifactAcceptsActiveRunPromptFollowUpWithFakeProvider),
            includeSecondFollowUp: false);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "RuntimeSidecar")]
    public Task CustomSidecarArtifactAcceptsTwoActiveRunPromptFollowUpsWithFakeProvider()
    {
        return RunActiveRunPromptFollowUpProofAsync(
            nameof(CustomSidecarArtifactAcceptsTwoActiveRunPromptFollowUpsWithFakeProvider),
            includeSecondFollowUp: true);
    }

    private async Task RunActiveRunPromptFollowUpProofAsync(string testName, bool includeSecondFollowUp)
    {
        _aggregateDeadline.Remaining(testName, AggregateSmokeDeadline);
        var artifactRoot = GetRequiredArtifactRoot(testName);

        var workspace = CreateTemporaryWorkspace(testName);
        var poisonedPathDirectory = CreatePoisonedOpencodeDirectory();
        var environmentRoot = CreateTemporaryEnvironmentRoot(testName);
        await using var provider = await OpenAICompatibleCaptureServer.StartAsync();
        var originalPath = Environment.GetEnvironmentVariable("PATH");
        var originalDevLaunch = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH");
        var originalAssetRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT");
        var originalUpstreamRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT");
        var originalConfigContent = Environment.GetEnvironmentVariable("OPENCODE_CONFIG_CONTENT");
        var originalConfig = Environment.GetEnvironmentVariable("OPENCODE_CONFIG");
        var originalDisableProjectConfig = Environment.GetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG");
        var originalEnvironmentRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT");

        try
        {
            Environment.SetEnvironmentVariable("PATH", poisonedPathDirectory + Path.PathSeparator + RemoveGlobalNpmBin(originalPath));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", "0");
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", artifactRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", GetSidecarEnvironmentRoot(environmentRoot));
            WriteOpenAICompatibleConfig(GetSidecarEnvironmentRoot(environmentRoot), provider.BaseUri);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", null);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", null);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", "1");

            _ = await AssertResolvedCustomOverrideSidecarAsync(artifactRoot, poisonedPathDirectory, environmentRoot, testName, AggregateToken);

            await using var session = await OpenCodeRuntime.StartSessionAsync(new OpenCodeRuntimeConfiguration
            {
                WorkspacePath = workspace,
                PrivateSidecarStateRoot = GetSidecarEnvironmentRoot(environmentRoot),
                RestoreLatestAutosaveOnStart = false,
                PreferredModel = new OpenCodeModelSelection("test", "test-model"),
            }, GetRuntimeStorageRoot(environmentRoot), cancellationToken: AggregateToken);
            var activeRunPromptSession = Assert.IsAssignableFrom<IOpenCodeActiveRunPromptSession>(session);
            var firstPrompt = $"OCA active-run first prompt {Guid.NewGuid():N}";
            var followUpPrompt = $"OCA active-run follow-up prompt {Guid.NewGuid():N}";
            var secondFollowUpPrompt = $"OCA active-run second follow-up prompt {Guid.NewGuid():N}";
            provider.DelayChatCompletionForBodyContaining(firstPrompt, TimeSpan.FromSeconds(8));

            await session.SubmitAsync(firstPrompt, AggregateToken);

            await provider.WaitForRequestBodyAsync(
                body => body.Contains(firstPrompt, StringComparison.Ordinal),
                _aggregateDeadline.Remaining(testName + " stage", TimeSpan.FromSeconds(60)), cancellationToken: AggregateToken);
            await WaitUntilAsync(
                () => session.State is OpenCodeSessionState.Running or OpenCodeSessionState.WaitingForTool,
                _aggregateDeadline.Remaining(testName + " stage", TimeSpan.FromSeconds(30)),
                () => DescribeSession(session));
            await WaitUntilAsync(
                () => session.Messages.Any(message =>
                    message.Role == OpenCodeMessageRole.User
                    && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text.Contains(firstPrompt, StringComparison.Ordinal))),
                _aggregateDeadline.Remaining(testName + " stage", TimeSpan.FromSeconds(30)),
                () => DescribeSession(session));
            Assert.True(session.Capabilities.SupportsActiveRunPromptFollowUp);
            await WaitForSessionConditionAsync(
                session,
                () => activeRunPromptSession.CanSubmitActiveRunPrompt,
                _aggregateDeadline.Remaining(testName + " stage", TimeSpan.FromSeconds(30)),
                () => DescribeSession(session));

            await activeRunPromptSession.SubmitActiveRunPromptAsync(new OpenCodePromptSubmission(followUpPrompt, Array.Empty<OpenCodePromptAttachment>()));

            await WaitUntilAsync(
                () => session.Messages.Any(message =>
                    message.Role == OpenCodeMessageRole.User
                    && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text.Contains(followUpPrompt, StringComparison.Ordinal))),
                _aggregateDeadline.Remaining(testName + " stage", TimeSpan.FromSeconds(30)),
                () => DescribeSession(session));

            if (includeSecondFollowUp)
            {
                await WaitForSessionConditionAsync(
                    session,
                    () => activeRunPromptSession.CanSubmitActiveRunPrompt,
                    _aggregateDeadline.Remaining(testName + " stage", TimeSpan.FromSeconds(30)),
                    () => DescribeSession(session));
                Assert.NotEqual(OpenCodeSessionState.Ready, session.State);
                await activeRunPromptSession.SubmitActiveRunPromptAsync(new OpenCodePromptSubmission(secondFollowUpPrompt, Array.Empty<OpenCodePromptAttachment>()));
                await WaitUntilAsync(
                    () => session.Messages.Any(message =>
                        message.Role == OpenCodeMessageRole.User
                        && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text.Contains(secondFollowUpPrompt, StringComparison.Ordinal))),
                    _aggregateDeadline.Remaining(testName + " stage", TimeSpan.FromSeconds(30)),
                    () => DescribeSession(session));
            }

            var followUpProviderBody = await provider.WaitForRequestBodyAsync(
                body => body.Contains(followUpPrompt, StringComparison.Ordinal)
                    && (!includeSecondFollowUp || body.Contains(secondFollowUpPrompt, StringComparison.Ordinal)),
                _aggregateDeadline.Remaining(testName + " stage", TimeSpan.FromSeconds(60)), cancellationToken: AggregateToken);

            Assert.Contains(followUpPrompt, followUpProviderBody, StringComparison.Ordinal);
            if (includeSecondFollowUp)
            {
                Assert.Contains(secondFollowUpPrompt, followUpProviderBody, StringComparison.Ordinal);
                Assert.True(
                    followUpProviderBody.IndexOf(followUpPrompt, StringComparison.Ordinal)
                    < followUpProviderBody.IndexOf(secondFollowUpPrompt, StringComparison.Ordinal));
                Assert.Equal(1, followUpProviderBody.Split(followUpPrompt, StringSplitOptions.None).Length - 1);
                Assert.Equal(1, followUpProviderBody.Split(secondFollowUpPrompt, StringSplitOptions.None).Length - 1);
            }
            await WaitUntilAsync(() => session.State == OpenCodeSessionState.Ready, _aggregateDeadline.Remaining(testName + " stage", TimeSpan.FromSeconds(60)), () => DescribeSession(session));
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", originalPath);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", originalDevLaunch);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", originalAssetRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", originalUpstreamRoot);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", originalConfigContent);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", originalConfig);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", originalDisableProjectConfig);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", originalEnvironmentRoot);

            try
            {
                Directory.Delete(poisonedPathDirectory, recursive: true);
            }
            catch
            {
            }

            TryDeleteDirectory(environmentRoot);

        }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task CustomSidecarArtifactCompactionReleasesStopAndConvergesAuthoritativeHandoff()
    {
        const string testName = nameof(CustomSidecarArtifactCompactionReleasesStopAndConvergesAuthoritativeHandoff);
        _aggregateDeadline.Remaining(testName, AggregateSmokeDeadline);
        var artifactRoot = GetRequiredArtifactRoot(testName);
        var workspace = CreateTemporaryWorkspace(testName);
        var poisonedPathDirectory = CreatePoisonedOpencodeDirectory();
        var environmentRoot = CreateTemporaryEnvironmentRoot(testName);
        await using var provider = await OpenAICompatibleCaptureServer.StartAsync();
        var originalPath = Environment.GetEnvironmentVariable("PATH");
        var originalDevLaunch = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH");
        var originalAssetRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT");
        var originalUpstreamRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT");
        var originalConfigContent = Environment.GetEnvironmentVariable("OPENCODE_CONFIG_CONTENT");
        var originalConfig = Environment.GetEnvironmentVariable("OPENCODE_CONFIG");
        var originalDisableProjectConfig = Environment.GetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG");
        var originalEnvironmentRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT");

        try
        {
            Environment.SetEnvironmentVariable("PATH", poisonedPathDirectory + Path.PathSeparator + RemoveGlobalNpmBin(originalPath));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", "0");
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", artifactRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", GetSidecarEnvironmentRoot(environmentRoot));
            WriteOpenAICompatibleConfig(GetSidecarEnvironmentRoot(environmentRoot), provider.BaseUri);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", null);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", null);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", "1");

            _ = await AssertResolvedCustomOverrideSidecarAsync(
                artifactRoot,
                poisonedPathDirectory,
                environmentRoot,
                testName,
                AggregateToken);
            await using var session = await OpenCodeRuntime.StartSessionAsync(
                new OpenCodeRuntimeConfiguration
                {
                    WorkspacePath = workspace,
                    PrivateSidecarStateRoot = GetSidecarEnvironmentRoot(environmentRoot),
                    RestoreLatestAutosaveOnStart = false,
                    PreferredModel = new OpenCodeModelSelection("test", "test-model"),
                },
                GetRuntimeStorageRoot(environmentRoot),
                cancellationToken: AggregateToken);
            var history = Assert.IsAssignableFrom<IOpenCodeTranscriptHistorySession>(session);
            var catalog = Assert.IsAssignableFrom<IOpenCodeSessionCatalogSession>(session);
            var a = $"OCA compact held A {Guid.NewGuid():N}";
            await session.SubmitAsync(a, AggregateToken);
            await WaitUntilAsync(
                () => session.State == OpenCodeSessionState.Ready,
                _aggregateDeadline.Remaining(testName + " initial", TimeSpan.FromSeconds(60)),
                () => DescribeSession(session));
            var baselineMarkers = session.Messages
                .Where(static message => message.Parts.OfType<OpenCodeCompactionMessagePart>().Any())
                .Select(static message => message.Id)
                .ToHashSet(StringComparer.Ordinal);
            var held = provider.HoldResponses();

            var compact = await ((IOpenCodeRuntimeActionSession)session)
                .ExecuteRuntimeActionAsync(OpenCodeRuntimeActionKind.Compact, AggregateToken)
                .WaitAsync(_aggregateDeadline.Remaining(testName + " local start", TimeSpan.FromSeconds(30)));
            Assert.Equal("Compaction requested.", compact.StatusText);
            await held.Entered.WaitAsync(_aggregateDeadline.Remaining(testName + " provider entry", TimeSpan.FromSeconds(30)));

            await session.CancelAsync(AggregateToken)
                .WaitAsync(_aggregateDeadline.Remaining(testName + " abort", TimeSpan.FromSeconds(30)));
            Assert.False(held.Release.Task.IsCompleted, "Stop must reach /abort while provider completion remains held.");
            held.Release.TrySetResult();

            await WaitUntilAsync(
                () => session.State == OpenCodeSessionState.Ready,
                _aggregateDeadline.Remaining(testName + " compact settle", TimeSpan.FromSeconds(60)),
                () => DescribeSession(session));
            await WaitUntilAsync(
                () => session.Messages.Any(message =>
                    !baselineMarkers.Contains(message.Id)
                    && message.Parts.OfType<OpenCodeCompactionMessagePart>().Any()),
                _aggregateDeadline.Remaining(testName + " stopped marker", TimeSpan.FromSeconds(30)),
                () => DescribeSession(session));
            var stoppedMarkers = session.Messages
                .Where(static message => message.Parts.OfType<OpenCodeCompactionMessagePart>().Any())
                .Select(static message => message.Id)
                .ToHashSet(StringComparer.Ordinal);
            var stoppedRegions = history.TranscriptBaseline.Regions
                .Select(static region => region.MarkerId)
                .ToHashSet(StringComparer.Ordinal);

            var completedCompact = await ((IOpenCodeRuntimeActionSession)session)
                .ExecuteRuntimeActionAsync(OpenCodeRuntimeActionKind.Compact, AggregateToken)
                .WaitAsync(_aggregateDeadline.Remaining(testName + " completion start", TimeSpan.FromSeconds(30)));
            Assert.Equal("Compaction requested.", completedCompact.StatusText);
            await WaitUntilAsync(
                () => session.State == OpenCodeSessionState.Ready,
                _aggregateDeadline.Remaining(testName + " completion settle", TimeSpan.FromSeconds(60)),
                () => DescribeSession(session));
            await WaitUntilAsync(
                () => history.TranscriptBaseline.Regions.Any(region => !stoppedRegions.Contains(region.MarkerId)),
                _aggregateDeadline.Remaining(testName + " region", TimeSpan.FromSeconds(60)),
                () => DescribeSession(session));
            var region = Assert.Single(
                history.TranscriptBaseline.Regions,
                candidate => !stoppedRegions.Contains(candidate.MarkerId));
            Assert.DoesNotContain(region.MarkerId, stoppedMarkers);
            Assert.Contains(session.Messages, message =>
                message.Id == region.SummaryMessageId
                && message.Role == OpenCodeMessageRole.Assistant
                && message.Metadata.IsSummaryMessage
                && message.Metadata.ParentMessageId == region.MarkerId);

            var b = $"OCA compact later B {Guid.NewGuid():N}";
            await session.SubmitAsync(b, AggregateToken);
            await WaitUntilAsync(
                () => session.Messages.Any(message =>
                    message.Role == OpenCodeMessageRole.User
                    && MessageContainsText(message, b)),
                _aggregateDeadline.Remaining(testName + " B admission", TimeSpan.FromSeconds(30)),
                () => DescribeSession(session));
            var bMessage = session.Messages.Single(message =>
                message.Role == OpenCodeMessageRole.User
                && MessageContainsText(message, b));
            await WaitUntilAsync(
                () => session.Messages.Any(message =>
                    message.Role == OpenCodeMessageRole.Assistant
                    && message.Metadata.ParentMessageId == bMessage.Id),
                _aggregateDeadline.Remaining(testName + " B response", TimeSpan.FromSeconds(60)),
                () => DescribeSession(session));
            Assert.Equal(OpenCodeSessionState.Ready, session.State);
            Assert.Contains(
                await catalog.ListSessionsAsync(cancellationToken: AggregateToken),
                item => item.Reference.SessionId == session.SessionId);
            Assert.Equal(region.MarkerId, Assert.Single(history.TranscriptBaseline.Regions, item => item.MarkerId == region.MarkerId).MarkerId);
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", originalPath);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", originalDevLaunch);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", originalAssetRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", originalUpstreamRoot);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", originalConfigContent);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", originalConfig);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", originalDisableProjectConfig);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", originalEnvironmentRoot);
            TryDeleteDirectory(poisonedPathDirectory);
            TryDeleteDirectory(workspace);
            TryDeleteDirectory(environmentRoot);
        }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task CustomSidecarArtifactSessionRunnerStartsSubmitsStreamsAndDisposesWithFakeProvider()
    {
        _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactSessionRunnerStartsSubmitsStreamsAndDisposesWithFakeProvider), AggregateSmokeDeadline);
        var artifactRoot = GetRequiredArtifactRoot(nameof(CustomSidecarArtifactSessionRunnerStartsSubmitsStreamsAndDisposesWithFakeProvider));

        var workspace = CreateTemporaryWorkspace(nameof(CustomSidecarArtifactSessionRunnerStartsSubmitsStreamsAndDisposesWithFakeProvider));
        var poisonedPathDirectory = CreatePoisonedOpencodeDirectory();
        var environmentRoot = CreateTemporaryEnvironmentRoot(nameof(CustomSidecarArtifactSessionRunnerStartsSubmitsStreamsAndDisposesWithFakeProvider));
        await using var provider = await OpenAICompatibleCaptureServer.StartAsync();
        var originalPath = Environment.GetEnvironmentVariable("PATH");
        var originalDevLaunch = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH");
        var originalAssetRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT");
        var originalUpstreamRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT");
        var originalConfigContent = Environment.GetEnvironmentVariable("OPENCODE_CONFIG_CONTENT");
        var originalConfig = Environment.GetEnvironmentVariable("OPENCODE_CONFIG");
        var originalDisableProjectConfig = Environment.GetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG");
        var originalEnvironmentRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT");
        var originalShell = Environment.GetEnvironmentVariable("SHELL");
        OpenCodeRuntimeSessionRunner? runner = null;

        try
        {
            Environment.SetEnvironmentVariable("PATH", poisonedPathDirectory + Path.PathSeparator + RemoveGlobalNpmBin(originalPath));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", "0");
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", artifactRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", GetSidecarEnvironmentRoot(environmentRoot));
            WriteOpenAICompatibleConfig(GetSidecarEnvironmentRoot(environmentRoot), provider.BaseUri);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", null);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", null);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", "1");
            if (!OperatingSystem.IsWindows() && File.Exists("/bin/sh"))
            {
                Environment.SetEnvironmentVariable("SHELL", "/bin/sh");
            }

            _ = await AssertResolvedCustomOverrideSidecarAsync(artifactRoot, poisonedPathDirectory, environmentRoot, nameof(CustomSidecarArtifactSessionRunnerStartsSubmitsStreamsAndDisposesWithFakeProvider), AggregateToken);

            runner = await OpenCodeRuntime.StartSessionRunnerAsync(new OpenCodeRuntimeConfiguration
            {
                WorkspacePath = workspace,
                PrivateSidecarStateRoot = GetSidecarEnvironmentRoot(environmentRoot),
                RestoreLatestAutosaveOnStart = false,
                PreferredModel = new OpenCodeModelSelection("test", "test-model"),
            }, GetRuntimeStorageRoot(environmentRoot), cancellationToken: AggregateToken);
            Assert.NotNull(runner.Session);
            var session = runner.Session!;
            var changeCount = 0;
            session.Changed += (_, _) => Interlocked.Increment(ref changeCount);

            Assert.True(runner.IsStarted);
            Assert.Equal(OpenCodeSessionState.Ready, session.State);

            var prompt = $"OCA runner fake provider proof {Guid.NewGuid():N}";
            await session.SubmitAsync(prompt, AggregateToken);

            await provider.WaitForRequestBodyAsync(
                body => body.Contains(prompt, StringComparison.Ordinal),
                _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactSessionRunnerStartsSubmitsStreamsAndDisposesWithFakeProvider) + " stage", TimeSpan.FromSeconds(60)), cancellationToken: AggregateToken);
            await WaitUntilAsync(() => !string.IsNullOrWhiteSpace(session.SessionId), _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactSessionRunnerStartsSubmitsStreamsAndDisposesWithFakeProvider) + " stage", TimeSpan.FromSeconds(30)));
            await WaitUntilAsync(
                () => session.Messages.Any(message =>
                    message.Role == OpenCodeMessageRole.Assistant
                    && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => !string.IsNullOrWhiteSpace(part.Text))),
                _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactSessionRunnerStartsSubmitsStreamsAndDisposesWithFakeProvider) + " stage", TimeSpan.FromSeconds(60)));
            await WaitUntilAsync(() => session.State == OpenCodeSessionState.Ready, _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactSessionRunnerStartsSubmitsStreamsAndDisposesWithFakeProvider) + " stage", TimeSpan.FromSeconds(60)), () => DescribeSession(session));
            var cancelPrompt = $"OCA runner cancel proof {Guid.NewGuid():N}";
            provider.DelayChatCompletionForBodyContaining(cancelPrompt, TimeSpan.FromSeconds(5));
            await session.SubmitAsync(cancelPrompt, AggregateToken);
            await provider.WaitForRequestBodyAsync(
                body => body.Contains(cancelPrompt, StringComparison.Ordinal),
                _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactSessionRunnerStartsSubmitsStreamsAndDisposesWithFakeProvider) + " stage", TimeSpan.FromSeconds(60)), cancellationToken: AggregateToken);
            await WaitUntilAsync(
                () => session.State is OpenCodeSessionState.Running or OpenCodeSessionState.WaitingForTool or OpenCodeSessionState.WaitingForApproval,
                _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactSessionRunnerStartsSubmitsStreamsAndDisposesWithFakeProvider) + " stage", TimeSpan.FromSeconds(30)),
                () => DescribeSession(session));
            await session.CancelAsync();
            await WaitUntilAsync(() => session.State == OpenCodeSessionState.Ready, _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactSessionRunnerStartsSubmitsStreamsAndDisposesWithFakeProvider) + " stage", TimeSpan.FromSeconds(60)), () => DescribeSession(session));

            Assert.True(changeCount > 0);
            Assert.NotEmpty(session.Messages);
        }
        finally
        {
            if (runner is not null)
            {
                await runner.DisposeAsync();
                Assert.False(runner.IsStarted);
            }

            Environment.SetEnvironmentVariable("PATH", originalPath);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", originalDevLaunch);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", originalAssetRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", originalUpstreamRoot);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", originalConfigContent);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", originalConfig);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", originalDisableProjectConfig);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", originalEnvironmentRoot);
            Environment.SetEnvironmentVariable("SHELL", originalShell);

            try
            {
                Directory.Delete(poisonedPathDirectory, recursive: true);
            }
            catch
            {
            }

            try
            {
                Directory.Delete(workspace, recursive: true);
            }
            catch
            {
            }

            TryDeleteDirectory(environmentRoot);
        }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task TwoBuiltInRuntimeSessionsShareOneSelectedSidecarProcess()
    {
        _aggregateDeadline.Remaining(nameof(TwoBuiltInRuntimeSessionsShareOneSelectedSidecarProcess), AggregateSmokeDeadline);
        var artifactRoot = GetRequiredArtifactRoot(nameof(TwoBuiltInRuntimeSessionsShareOneSelectedSidecarProcess));

        var repoRoot = FindRepoRoot();
        var poisonedPathDirectory = CreatePoisonedOpencodeDirectory();
        var environmentRoot = CreateTemporaryEnvironmentRoot(nameof(TwoBuiltInRuntimeSessionsShareOneSelectedSidecarProcess));
        await using var provider = await OpenAICompatibleCaptureServer.StartAsync();
        var originalPath = Environment.GetEnvironmentVariable("PATH");
        var originalDevLaunch = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH");
        var originalAssetRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT");
        var originalUpstreamRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT");
        var originalConfigContent = Environment.GetEnvironmentVariable("OPENCODE_CONFIG_CONTENT");
        var originalConfig = Environment.GetEnvironmentVariable("OPENCODE_CONFIG");
        var originalDisableProjectConfig = Environment.GetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG");
        var originalEnvironmentRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT");

        try
        {
            Environment.SetEnvironmentVariable("PATH", poisonedPathDirectory + Path.PathSeparator + RemoveGlobalNpmBin(originalPath));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", "0");
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", artifactRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", GetSidecarEnvironmentRoot(environmentRoot));
            WriteOpenAICompatibleConfig(GetSidecarEnvironmentRoot(environmentRoot), provider.BaseUri);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", null);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", null);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", "1");

            _ = await AssertResolvedCustomOverrideSidecarAsync(artifactRoot, poisonedPathDirectory, environmentRoot, nameof(TwoBuiltInRuntimeSessionsShareOneSelectedSidecarProcess), AggregateToken);

            var startedBefore = OpenCodeSharedSidecarLeaseManager.Shared.StartedProcessCount;
            var configuration = new OpenCodeRuntimeConfiguration
            {
                WorkspacePath = repoRoot,
                PrivateSidecarStateRoot = GetSidecarEnvironmentRoot(environmentRoot),
                CreateSessionOnStart = true,
                PreferredModel = new OpenCodeModelSelection("test", "test-model"),
            };

            var sessions = await Task.WhenAll(
                OpenCodeRuntime.StartSessionAsync(configuration, GetRuntimeStorageRoot(environmentRoot), cancellationToken: AggregateToken),
                OpenCodeRuntime.StartSessionAsync(configuration, GetRuntimeStorageRoot(environmentRoot), cancellationToken: AggregateToken));

            await using var first = sessions[0];
            await using var second = sessions[1];

            Assert.False(string.IsNullOrWhiteSpace(first.SessionId));
            Assert.False(string.IsNullOrWhiteSpace(second.SessionId));
            Assert.NotEqual(first.SessionId, second.SessionId);
            Assert.Equal(OpenCodeSessionState.Ready, first.State);
            Assert.Equal(OpenCodeSessionState.Ready, second.State);
            Assert.Equal(startedBefore + 1, OpenCodeSharedSidecarLeaseManager.Shared.StartedProcessCount);
            Assert.True(OpenCodeSharedSidecarLeaseManager.Shared.ActiveEntryCount >= 1);
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", originalPath);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", originalDevLaunch);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", originalAssetRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", originalUpstreamRoot);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", originalConfigContent);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", originalConfig);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", originalDisableProjectConfig);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", originalEnvironmentRoot);

            try
            {
                Directory.Delete(poisonedPathDirectory, recursive: true);
            }
            catch
            {
            }

            TryDeleteDirectory(environmentRoot);
        }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task SelectedBuiltInSidecarRequiresGeneratedBasicAuthForHttpAndGlobalEventRoutes()
    {
        _aggregateDeadline.Remaining(nameof(SelectedBuiltInSidecarRequiresGeneratedBasicAuthForHttpAndGlobalEventRoutes), AggregateSmokeDeadline);
        var artifactRoot = GetRequiredArtifactRoot(nameof(SelectedBuiltInSidecarRequiresGeneratedBasicAuthForHttpAndGlobalEventRoutes));

        var workspace = CreateTemporaryWorkspace(nameof(SelectedBuiltInSidecarRequiresGeneratedBasicAuthForHttpAndGlobalEventRoutes));
        var poisonedPathDirectory = CreatePoisonedOpencodeDirectory();
        var environmentRoot = CreateTemporaryEnvironmentRoot(nameof(SelectedBuiltInSidecarRequiresGeneratedBasicAuthForHttpAndGlobalEventRoutes));
        var originalPath = Environment.GetEnvironmentVariable("PATH");
        var originalDevLaunch = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH");
        var originalAssetRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT");
        var originalUpstreamRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT");
        var originalConfigContent = Environment.GetEnvironmentVariable("OPENCODE_CONFIG_CONTENT");
        var originalConfig = Environment.GetEnvironmentVariable("OPENCODE_CONFIG");
        var originalDisableProjectConfig = Environment.GetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG");
        var originalEnvironmentRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT");

        try
        {
            Environment.SetEnvironmentVariable("PATH", poisonedPathDirectory + Path.PathSeparator + RemoveGlobalNpmBin(originalPath));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", "0");
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", artifactRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", GetSidecarEnvironmentRoot(environmentRoot));
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", null);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", null);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", "1");

            _ = await AssertResolvedCustomOverrideSidecarAsync(artifactRoot, poisonedPathDirectory, environmentRoot, nameof(SelectedBuiltInSidecarRequiresGeneratedBasicAuthForHttpAndGlobalEventRoutes), AggregateToken);

            await using var lease = await OpenCodeSharedSidecarLeaseManager.Shared.AcquireAsync(
                new OpenCodeSidecarLeaseRequest(
                    workspace,
                    "127.0.0.1",
                    0,
                    false,
                    SidecarEnvironmentRoot: GetSidecarEnvironmentRoot(environmentRoot)),
                AggregateToken);
            Assert.NotNull(lease.Credentials);

            using var unauthenticatedClient = CreateSidecarHttpClient(lease.Endpoint, credentials: null, workspace);
            await AssertRejectedWithoutAuthenticationAsync(unauthenticatedClient, HttpMethod.Get, "/global/health", AggregateToken);
            await AssertRejectedWithoutAuthenticationAsync(unauthenticatedClient, HttpMethod.Get, "/session", AggregateToken);
            await AssertRejectedWithoutAuthenticationAsync(unauthenticatedClient, HttpMethod.Get, "/global/event", AggregateToken, HttpCompletionOption.ResponseHeadersRead);

            using var authenticatedClient = CreateSidecarHttpClient(lease.Endpoint, lease.Credentials, workspace);
            await AssertSuccessfulAuthenticatedRequestAsync(authenticatedClient, HttpMethod.Get, "/global/health", AggregateToken);
            await AssertSuccessfulAuthenticatedRequestAsync(authenticatedClient, HttpMethod.Get, "/session", AggregateToken);
            await AssertSuccessfulAuthenticatedRequestAsync(authenticatedClient, HttpMethod.Get, "/global/event", AggregateToken, HttpCompletionOption.ResponseHeadersRead);
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", originalPath);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", originalDevLaunch);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", originalAssetRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", originalUpstreamRoot);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", originalConfigContent);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", originalConfig);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", originalDisableProjectConfig);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", originalEnvironmentRoot);

            try
            {
                Directory.Delete(poisonedPathDirectory, recursive: true);
            }
            catch
            {
            }

            TryDeleteDirectory(environmentRoot);

            try
            {
                Directory.Delete(workspace, recursive: true);
            }
            catch
            {
            }
        }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task CrossWorkspaceBuiltInRuntimeSessionsShareOneSelectedSidecarProcessAndKeepCatalogsIsolated()
    {
        _aggregateDeadline.Remaining(nameof(CrossWorkspaceBuiltInRuntimeSessionsShareOneSelectedSidecarProcessAndKeepCatalogsIsolated), AggregateSmokeDeadline);
        var artifactRoot = GetRequiredArtifactRoot(nameof(CrossWorkspaceBuiltInRuntimeSessionsShareOneSelectedSidecarProcessAndKeepCatalogsIsolated));

        var firstWorkspace = CreateTemporaryWorkspace(nameof(CrossWorkspaceBuiltInRuntimeSessionsShareOneSelectedSidecarProcessAndKeepCatalogsIsolated) + "A");
        var secondWorkspace = CreateTemporaryWorkspace(nameof(CrossWorkspaceBuiltInRuntimeSessionsShareOneSelectedSidecarProcessAndKeepCatalogsIsolated) + "B");
        var poisonedPathDirectory = CreatePoisonedOpencodeDirectory();
        var environmentRoot = CreateTemporaryEnvironmentRoot(nameof(CrossWorkspaceBuiltInRuntimeSessionsShareOneSelectedSidecarProcessAndKeepCatalogsIsolated));
        await using var provider = await OpenAICompatibleCaptureServer.StartAsync();
        var originalPath = Environment.GetEnvironmentVariable("PATH");
        var originalDevLaunch = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH");
        var originalAssetRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT");
        var originalUpstreamRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT");
        var originalConfigContent = Environment.GetEnvironmentVariable("OPENCODE_CONFIG_CONTENT");
        var originalConfig = Environment.GetEnvironmentVariable("OPENCODE_CONFIG");
        var originalDisableProjectConfig = Environment.GetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG");
        var originalEnvironmentRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT");
        var originalShell = Environment.GetEnvironmentVariable("SHELL");

        try
        {
            Environment.SetEnvironmentVariable("PATH", poisonedPathDirectory + Path.PathSeparator + RemoveGlobalNpmBin(originalPath));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", "0");
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", artifactRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", GetSidecarEnvironmentRoot(environmentRoot));
            WriteOpenAICompatibleConfig(GetSidecarEnvironmentRoot(environmentRoot), provider.BaseUri);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", null);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", null);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", "1");
            if (!OperatingSystem.IsWindows() && File.Exists("/bin/sh"))
            {
                Environment.SetEnvironmentVariable("SHELL", "/bin/sh");
            }

            _ = await AssertResolvedCustomOverrideSidecarAsync(artifactRoot, poisonedPathDirectory, environmentRoot, nameof(CrossWorkspaceBuiltInRuntimeSessionsShareOneSelectedSidecarProcessAndKeepCatalogsIsolated), AggregateToken);

            var startedBefore = OpenCodeSharedSidecarLeaseManager.Shared.StartedProcessCount;
            var firstConfiguration = new OpenCodeRuntimeConfiguration
            {
                WorkspacePath = firstWorkspace,
                PrivateSidecarStateRoot = GetSidecarEnvironmentRoot(environmentRoot),
                CreateSessionOnStart = true,
                PreferredModel = new OpenCodeModelSelection("test", "test-model"),
            };
            var secondConfiguration = new OpenCodeRuntimeConfiguration
            {
                WorkspacePath = secondWorkspace,
                PrivateSidecarStateRoot = GetSidecarEnvironmentRoot(environmentRoot),
                CreateSessionOnStart = true,
                PreferredModel = new OpenCodeModelSelection("test", "test-model"),
            };

            var firstFileName = $"first-workspace-{Guid.NewGuid():N}.txt";
            var secondFileName = $"second-workspace-{Guid.NewGuid():N}.txt";
            File.WriteAllText(Path.Combine(firstWorkspace, firstFileName), "first workspace only");
            File.WriteAllText(Path.Combine(secondWorkspace, secondFileName), "second workspace only");

            var sessions = await Task.WhenAll(
                OpenCodeRuntime.StartSessionAsync(firstConfiguration, GetRuntimeStorageRoot(environmentRoot), cancellationToken: AggregateToken),
                OpenCodeRuntime.StartSessionAsync(secondConfiguration, GetRuntimeStorageRoot(environmentRoot), cancellationToken: AggregateToken));

            await using var first = sessions[0];
            await using var second = sessions[1];
            var secondTranscriptChanges = 0;
            second.Changed += (_, args) =>
            {
                if (args.HasChange(OpenCodeSessionChangeKind.Transcript))
                {
                    Interlocked.Increment(ref secondTranscriptChanges);
                }
            };

            Assert.False(string.IsNullOrWhiteSpace(first.SessionId));
            Assert.False(string.IsNullOrWhiteSpace(second.SessionId));
            Assert.NotEqual(first.SessionId, second.SessionId);
            Assert.Equal(startedBefore + 1, OpenCodeSharedSidecarLeaseManager.Shared.StartedProcessCount);

            var firstCatalog = await ((IOpenCodeSessionCatalogSession)first).ListSessionsAsync(cancellationToken: AggregateToken);
            var secondCatalog = await ((IOpenCodeSessionCatalogSession)second).ListSessionsAsync(cancellationToken: AggregateToken);

            Assert.Contains(firstCatalog, item => item.Reference.SessionId == first.SessionId);
            Assert.DoesNotContain(firstCatalog, item => item.Reference.SessionId == second.SessionId);
            Assert.Contains(secondCatalog, item => item.Reference.SessionId == second.SessionId);
            Assert.DoesNotContain(secondCatalog, item => item.Reference.SessionId == first.SessionId);

            var firstFiles = await ((IOpenCodeFileMentionSession)first).SearchFilesAsync("first-workspace", includeDirectories: false, limit: 20, cancellationToken: AggregateToken);
            var secondFiles = await ((IOpenCodeFileMentionSession)second).SearchFilesAsync("second-workspace", includeDirectories: false, limit: 20, cancellationToken: AggregateToken);

            Assert.Contains(firstFiles, item => item.Path.Contains(firstFileName, StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(firstFiles, item => item.Path.Contains(secondFileName, StringComparison.OrdinalIgnoreCase));
            Assert.Contains(secondFiles, item => item.Path.Contains(secondFileName, StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(secondFiles, item => item.Path.Contains(firstFileName, StringComparison.OrdinalIgnoreCase));

            var firstShellSentinel = $"FIRST_SHELL_{Guid.NewGuid():N}";
            var secondShellSentinel = $"SECOND_SHELL_{Guid.NewGuid():N}";
            await ((IOpenCodeShellCommandSession)first).ExecuteShellCommandAsync(new OpenCodeShellCommandInvocation(CreateWorkspaceEchoCommand(firstShellSentinel, firstFileName)), AggregateToken);
            await WaitUntilAsync(
                () => SessionContainsToolOutput(first, firstShellSentinel),
                _aggregateDeadline.Remaining(nameof(CrossWorkspaceBuiltInRuntimeSessionsShareOneSelectedSidecarProcessAndKeepCatalogsIsolated) + " stage", TimeSpan.FromSeconds(60)),
                () => DescribeSession(first));
            await Task.Delay(TimeSpan.FromSeconds(2), AggregateToken);

            Assert.DoesNotContain(
                second.Messages,
                message => MessageContainsText(message, firstShellSentinel) || MessageContainsToolOutput(message, firstShellSentinel));
            Assert.DoesNotContain(
                second.ToolActivities,
                activity => ActivityContainsText(activity, firstShellSentinel));

            var transcriptChangesAfterFirstShell = secondTranscriptChanges;
            await ((IOpenCodeShellCommandSession)second).ExecuteShellCommandAsync(new OpenCodeShellCommandInvocation(CreateWorkspaceEchoCommand(secondShellSentinel, secondFileName)), AggregateToken);
            await WaitUntilAsync(
                () => SessionContainsToolOutput(second, secondShellSentinel),
                _aggregateDeadline.Remaining(nameof(CrossWorkspaceBuiltInRuntimeSessionsShareOneSelectedSidecarProcessAndKeepCatalogsIsolated) + " stage", TimeSpan.FromSeconds(60)),
                () => DescribeSession(second));
            await WaitUntilAsync(
                () => Volatile.Read(ref secondTranscriptChanges) > transcriptChangesAfterFirstShell,
                TimeSpan.FromSeconds(5),
                () => DescribeSession(second));
            Assert.DoesNotContain(
                first.Messages,
                message => MessageContainsText(message, secondShellSentinel) || MessageContainsToolOutput(message, secondShellSentinel));
            Assert.DoesNotContain(
                first.ToolActivities,
                activity => ActivityContainsText(activity, secondShellSentinel));
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", originalPath);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", originalDevLaunch);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", originalAssetRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", originalUpstreamRoot);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", originalConfigContent);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", originalConfig);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", originalDisableProjectConfig);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", originalEnvironmentRoot);
            Environment.SetEnvironmentVariable("SHELL", originalShell);

            try
            {
                Directory.Delete(poisonedPathDirectory, recursive: true);
            }
            catch
            {
            }

            TryDeleteDirectory(environmentRoot);

            try
            {
                Directory.Delete(firstWorkspace, recursive: true);
            }
            catch
            {
            }

            try
            {
                Directory.Delete(secondWorkspace, recursive: true);
            }
            catch
            {
            }
        }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task CustomSidecarArtifactSupportsSessionCatalogAndExistingSessionAttach()
    {
        _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactSupportsSessionCatalogAndExistingSessionAttach), AggregateSmokeDeadline);
        var artifactRoot = GetRequiredArtifactRoot(nameof(CustomSidecarArtifactSupportsSessionCatalogAndExistingSessionAttach));

        var workspaceRoot = CreateTemporaryWorkspace(nameof(CustomSidecarArtifactSupportsSessionCatalogAndExistingSessionAttach));
        var poisonedPathDirectory = CreatePoisonedOpencodeDirectory();
        var environmentRoot = CreateTemporaryEnvironmentRoot(nameof(CustomSidecarArtifactSupportsSessionCatalogAndExistingSessionAttach));
        await using var provider = await OpenAICompatibleCaptureServer.StartAsync();
        var originalPath = Environment.GetEnvironmentVariable("PATH");
        var originalDevLaunch = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH");
        var originalAssetRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT");
        var originalUpstreamRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT");
        var originalConfigContent = Environment.GetEnvironmentVariable("OPENCODE_CONFIG_CONTENT");
        var originalConfig = Environment.GetEnvironmentVariable("OPENCODE_CONFIG");
        var originalDisableProjectConfig = Environment.GetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG");
        var originalEnvironmentRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT");

        try
        {
            Environment.SetEnvironmentVariable("PATH", poisonedPathDirectory + Path.PathSeparator + RemoveGlobalNpmBin(originalPath));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", "0");
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", artifactRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", GetSidecarEnvironmentRoot(environmentRoot));
            WriteOpenAICompatibleConfig(GetSidecarEnvironmentRoot(environmentRoot), provider.BaseUri);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", null);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", null);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", "1");

            _ = await AssertResolvedCustomOverrideSidecarAsync(artifactRoot, poisonedPathDirectory, environmentRoot, nameof(CustomSidecarArtifactSupportsSessionCatalogAndExistingSessionAttach), AggregateToken);

            var titleSentinel = $"OCA catalog attach title {Guid.NewGuid():N}";
            var promptSentinel = $"OCA catalog attach prompt {Guid.NewGuid():N}";
            string createdSessionId;

            await using (var first = await OpenCodeRuntime.StartSessionAsync(new OpenCodeRuntimeConfiguration
            {
                WorkspacePath = workspaceRoot,
                PrivateSidecarStateRoot = GetSidecarEnvironmentRoot(environmentRoot),
                CreateSessionOnStart = true,
                RestoreLatestAutosaveOnStart = false,
                SessionTitle = titleSentinel,
                PreferredModel = new OpenCodeModelSelection("test", "test-model"),
            }, GetRuntimeStorageRoot(environmentRoot), cancellationToken: AggregateToken))
            {
                Assert.Equal(OpenCodeSessionState.Ready, first.State);
                Assert.False(string.IsNullOrWhiteSpace(first.SessionId));
                createdSessionId = first.SessionId!;

                var catalog = Assert.IsAssignableFrom<IOpenCodeSessionCatalogSession>(first);
                var sessions = await catalog.ListSessionsAsync(cancellationToken: AggregateToken);
                var listedSession = Assert.Single(sessions.Where(item => string.Equals(item.Reference.SessionId, createdSessionId, StringComparison.Ordinal)));
                Assert.Equal(titleSentinel, listedSession.Reference.Title);

                var loadedSession = await catalog.GetSessionAsync(createdSessionId, AggregateToken);
                Assert.NotNull(loadedSession);
                Assert.Equal(createdSessionId, loadedSession!.Reference.SessionId);
                Assert.Equal(titleSentinel, loadedSession.Reference.Title);

                var childSessions = await catalog.ListChildSessionsAsync(createdSessionId, AggregateToken);
                Assert.Empty(childSessions);
                Assert.True(first.Capabilities.SupportsSessionCatalog);
                Assert.Equal(OpenCodeRuntimeRouteSupport.Supported, first.Capabilities.SessionCatalogRouteState);

                await first.SubmitAsync(promptSentinel, AggregateToken);
                await provider.WaitForRequestBodyAsync(
                    body => body.Contains(promptSentinel, StringComparison.Ordinal),
                    _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactSupportsSessionCatalogAndExistingSessionAttach) + " stage", TimeSpan.FromSeconds(60)), cancellationToken: AggregateToken);
                await WaitUntilAsync(() => first.State == OpenCodeSessionState.Ready, _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactSupportsSessionCatalogAndExistingSessionAttach) + " stage", TimeSpan.FromSeconds(60)));
                await WaitUntilAsync(
                    () => first.Messages.Any(message =>
                        message.Role == OpenCodeMessageRole.User
                        && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text.Contains(promptSentinel, StringComparison.Ordinal))),
                    _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactSupportsSessionCatalogAndExistingSessionAttach) + " stage", TimeSpan.FromSeconds(30)));
            }

            await using var attached = await OpenCodeRuntime.StartSessionAsync(new OpenCodeRuntimeConfiguration
            {
                WorkspacePath = workspaceRoot,
                PrivateSidecarStateRoot = GetSidecarEnvironmentRoot(environmentRoot),
                ExistingSessionId = createdSessionId,
                CreateSessionOnStart = false,
                RestoreLatestAutosaveOnStart = false,
                PreferredModel = new OpenCodeModelSelection("test", "test-model"),
            }, GetRuntimeStorageRoot(environmentRoot), cancellationToken: AggregateToken);

            Assert.Equal(createdSessionId, attached.SessionId);
            Assert.Equal(OpenCodeSessionState.Ready, attached.State);
            await WaitUntilAsync(
                () => attached.Messages.Any(message =>
                    message.Role == OpenCodeMessageRole.User
                    && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text.Contains(promptSentinel, StringComparison.Ordinal))),
                _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactSupportsSessionCatalogAndExistingSessionAttach) + " stage", TimeSpan.FromSeconds(30)));
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", originalPath);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", originalDevLaunch);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", originalAssetRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", originalUpstreamRoot);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", originalConfigContent);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", originalConfig);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", originalDisableProjectConfig);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", originalEnvironmentRoot);

            try
            {
                Directory.Delete(poisonedPathDirectory, recursive: true);
            }
            catch
            {
            }

            TryDeleteDirectory(environmentRoot);

            try
            {
                Directory.Delete(workspaceRoot, recursive: true);
            }
            catch
            {
            }
        }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task SupportedSidecarArtifactExposesStagedContextRoute()
    {
        _aggregateDeadline.Remaining(nameof(SupportedSidecarArtifactExposesStagedContextRoute), AggregateSmokeDeadline);
        var artifactRoot = GetRequiredArtifactRoot(nameof(SupportedSidecarArtifactExposesStagedContextRoute));

        var repoRoot = FindRepoRoot();
        var poisonedPathDirectory = CreatePoisonedOpencodeDirectory();
        var environmentRoot = CreateTemporaryEnvironmentRoot(nameof(SupportedSidecarArtifactExposesStagedContextRoute));
        await using var provider = await OpenAICompatibleCaptureServer.StartAsync();
        var originalPath = Environment.GetEnvironmentVariable("PATH");
        var originalDevLaunch = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH");
        var originalAssetRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT");
        var originalUpstreamRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT");
        var originalConfigContent = Environment.GetEnvironmentVariable("OPENCODE_CONFIG_CONTENT");
        var originalConfig = Environment.GetEnvironmentVariable("OPENCODE_CONFIG");
        var originalDisableProjectConfig = Environment.GetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG");
        var originalEnvironmentRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT");

        try
        {
            Environment.SetEnvironmentVariable("PATH", poisonedPathDirectory + Path.PathSeparator + RemoveGlobalNpmBin(originalPath));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", "0");
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", artifactRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", GetSidecarEnvironmentRoot(environmentRoot));
            WriteOpenAICompatibleConfig(GetSidecarEnvironmentRoot(environmentRoot), provider.BaseUri);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", null);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", null);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", "1");

            _ = await AssertResolvedCustomOverrideSidecarAsync(artifactRoot, poisonedPathDirectory, environmentRoot, nameof(SupportedSidecarArtifactExposesStagedContextRoute), AggregateToken);

            var configuration = new OpenCodeRuntimeConfiguration
            {
                WorkspacePath = repoRoot,
                PrivateSidecarStateRoot = GetSidecarEnvironmentRoot(environmentRoot),
                RestoreLatestAutosaveOnStart = false,
                PreferredModel = new OpenCodeModelSelection("test", "test-model"),
            };

            await using var session = await OpenCodeRuntime.StartSessionAsync(configuration, GetRuntimeStorageRoot(environmentRoot), cancellationToken: AggregateToken);
            var stagedSession = Assert.IsAssignableFrom<IOpenCodeStagedContextSession>(session);
            var stagedStatusSession = Assert.IsAssignableFrom<IOpenCodeStagedContextStatusSession>(session);

            Assert.Equal(OpenCodeSessionState.Ready, session.State);
            Assert.True(string.IsNullOrWhiteSpace(session.SessionId));
            Assert.False(session.Capabilities.SupportsStagedContext);
            Assert.Equal(OpenCodeStagedContextStatus.Empty, stagedStatusSession.StagedContextStatus);
            Assert.Empty(session.Messages);

            var payload = BuildAsciiPayload("OCA-STAGED-CONTEXT-LIVE", 4096);
            var expectedBytes = Encoding.UTF8.GetByteCount(payload);
            var expectedTokens = (long)Math.Round(payload.Length / 4d, MidpointRounding.AwayFromZero);

            await stagedSession.StageContextAsync(new OpenCodeStagedContext(payload)
            {
                Id = "live-staged-context-route",
                Label = "Live staged context route proof",
            });

            Assert.False(string.IsNullOrWhiteSpace(session.SessionId));
            Assert.Equal(OpenCodeSessionState.Ready, session.State);
            Assert.Null(session.LastError);
            Assert.True(session.Capabilities.SupportsStagedContext);
            Assert.Equal(new OpenCodeStagedContextStatus(1, expectedBytes, expectedTokens), stagedStatusSession.StagedContextStatus);
            Assert.Empty(session.Messages);
            Assert.DoesNotContain(
                session.Messages,
                message => message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text.Contains(payload, StringComparison.Ordinal)));

            await stagedSession.ClearStagedContextAsync("live-staged-context-route");

            Assert.True(session.Capabilities.SupportsStagedContext);
            Assert.Equal(OpenCodeStagedContextStatus.Empty, stagedStatusSession.StagedContextStatus);
            Assert.Empty(session.Messages);
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", originalPath);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", originalDevLaunch);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", originalAssetRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", originalUpstreamRoot);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", originalConfigContent);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", originalConfig);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", originalDisableProjectConfig);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", originalEnvironmentRoot);

            try
            {
                Directory.Delete(poisonedPathDirectory, recursive: true);
            }
            catch
            {
            }

            TryDeleteDirectory(environmentRoot);

        }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task SupportedSidecarArtifactInjectsStagedContextIntoNextProviderRequestOnly()
    {
        _aggregateDeadline.Remaining(nameof(SupportedSidecarArtifactInjectsStagedContextIntoNextProviderRequestOnly), AggregateSmokeDeadline);
        var artifactRoot = GetRequiredArtifactRoot(nameof(SupportedSidecarArtifactInjectsStagedContextIntoNextProviderRequestOnly));

        var repoRoot = FindRepoRoot();
        var poisonedPathDirectory = CreatePoisonedOpencodeDirectory();
        var environmentRoot = CreateTemporaryEnvironmentRoot(nameof(SupportedSidecarArtifactInjectsStagedContextIntoNextProviderRequestOnly));
        await using var provider = await OpenAICompatibleCaptureServer.StartAsync();
        var originalPath = Environment.GetEnvironmentVariable("PATH");
        var originalDevLaunch = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH");
        var originalAssetRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT");
        var originalUpstreamRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT");
        var originalConfigContent = Environment.GetEnvironmentVariable("OPENCODE_CONFIG_CONTENT");
        var originalConfig = Environment.GetEnvironmentVariable("OPENCODE_CONFIG");
        var originalDisableProjectConfig = Environment.GetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG");
        var originalEnvironmentRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT");

        try
        {
            Environment.SetEnvironmentVariable("PATH", poisonedPathDirectory + Path.PathSeparator + RemoveGlobalNpmBin(originalPath));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", "0");
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", artifactRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", GetSidecarEnvironmentRoot(environmentRoot));
            WriteOpenAICompatibleConfig(GetSidecarEnvironmentRoot(environmentRoot), provider.BaseUri, buildSteps: 2);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", null);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", null);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", "1");

            _ = await AssertResolvedCustomOverrideSidecarAsync(artifactRoot, poisonedPathDirectory, environmentRoot, nameof(SupportedSidecarArtifactInjectsStagedContextIntoNextProviderRequestOnly), AggregateToken);

            var configuration = new OpenCodeRuntimeConfiguration
            {
                WorkspacePath = repoRoot,
                PrivateSidecarStateRoot = GetSidecarEnvironmentRoot(environmentRoot),
                RestoreLatestAutosaveOnStart = false,
                PreferredModel = new OpenCodeModelSelection("test", "test-model"),
            };

            await using var session = await OpenCodeRuntime.StartSessionAsync(configuration, GetRuntimeStorageRoot(environmentRoot), cancellationToken: AggregateToken);
            var stagedSession = Assert.IsAssignableFrom<IOpenCodeStagedContextSession>(session);
            var stagedStatusSession = Assert.IsAssignableFrom<IOpenCodeStagedContextStatusSession>(session);
            var hiddenSentinel = $"OCA-HIDDEN-STAGED-CONTEXT-{Guid.NewGuid():N}";
            var visiblePrompt = $"OCA visible first prompt {Guid.NewGuid():N}";
            var secondPrompt = $"OCA visible second prompt {Guid.NewGuid():N}";

            await stagedSession.StageContextAsync(new OpenCodeStagedContext($"Provider-only sentinel: {hiddenSentinel}")
            {
                Id = "provider-request-proof",
                Label = "Provider request proof",
            });

            Assert.Equal(1, stagedStatusSession.StagedContextStatus.Count);

            await session.SubmitAsync(visiblePrompt, AggregateToken);

            var firstProviderBody = await provider.WaitForRequestBodyAsync(
                body => body.Contains(visiblePrompt, StringComparison.Ordinal)
                        && body.Contains(hiddenSentinel, StringComparison.Ordinal),
                _aggregateDeadline.Remaining(nameof(SupportedSidecarArtifactInjectsStagedContextIntoNextProviderRequestOnly) + " stage", TimeSpan.FromSeconds(60)), cancellationToken: AggregateToken);

            Assert.Contains(hiddenSentinel, firstProviderBody, StringComparison.Ordinal);
            Assert.DoesNotContain(
                session.Messages,
                message => message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text.Contains(hiddenSentinel, StringComparison.Ordinal)));

            await WaitUntilAsync(() => session.State == OpenCodeSessionState.Ready, _aggregateDeadline.Remaining(nameof(SupportedSidecarArtifactInjectsStagedContextIntoNextProviderRequestOnly) + " stage", TimeSpan.FromSeconds(60)));
            await WaitUntilAsync(
                () => session.Messages.Any(message =>
                    message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text.Contains(visiblePrompt, StringComparison.Ordinal))),
                _aggregateDeadline.Remaining(nameof(SupportedSidecarArtifactInjectsStagedContextIntoNextProviderRequestOnly) + " stage", TimeSpan.FromSeconds(30)));
            Assert.DoesNotContain(
                session.Messages,
                message => message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text.Contains(hiddenSentinel, StringComparison.Ordinal)));
            Assert.Equal(OpenCodeStagedContextStatus.Empty, stagedStatusSession.StagedContextStatus);

            await session.SubmitAsync(secondPrompt, AggregateToken);

            var secondProviderBody = await provider.WaitForRequestBodyAsync(
                body => body.Contains(secondPrompt, StringComparison.Ordinal)
                        && !body.Contains("Generate a title for this conversation", StringComparison.Ordinal),
                _aggregateDeadline.Remaining(nameof(SupportedSidecarArtifactInjectsStagedContextIntoNextProviderRequestOnly) + " stage", TimeSpan.FromSeconds(60)), cancellationToken: AggregateToken);

            Assert.DoesNotContain(hiddenSentinel, secondProviderBody, StringComparison.Ordinal);
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", originalPath);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", originalDevLaunch);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", originalAssetRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", originalUpstreamRoot);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", originalConfigContent);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", originalConfig);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", originalDisableProjectConfig);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", originalEnvironmentRoot);

            try
            {
                Directory.Delete(poisonedPathDirectory, recursive: true);
            }
            catch
            {
            }

            TryDeleteDirectory(environmentRoot);

        }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task CustomSidecarArtifactAppendsVisibleContextHistoryWithoutProviderRequestAndNextPromptIncludesIt()
    {
        _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactAppendsVisibleContextHistoryWithoutProviderRequestAndNextPromptIncludesIt), AggregateSmokeDeadline);
        var artifactRoot = GetRequiredArtifactRoot(nameof(CustomSidecarArtifactAppendsVisibleContextHistoryWithoutProviderRequestAndNextPromptIncludesIt));

        var repoRoot = FindRepoRoot();
        var poisonedPathDirectory = CreatePoisonedOpencodeDirectory();
        var environmentRoot = CreateTemporaryEnvironmentRoot(nameof(CustomSidecarArtifactAppendsVisibleContextHistoryWithoutProviderRequestAndNextPromptIncludesIt));
        await using var provider = await OpenAICompatibleCaptureServer.StartAsync();
        var originalPath = Environment.GetEnvironmentVariable("PATH");
        var originalDevLaunch = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH");
        var originalAssetRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT");
        var originalUpstreamRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT");
        var originalConfigContent = Environment.GetEnvironmentVariable("OPENCODE_CONFIG_CONTENT");
        var originalConfig = Environment.GetEnvironmentVariable("OPENCODE_CONFIG");
        var originalDisableProjectConfig = Environment.GetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG");
        var originalEnvironmentRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT");

        try
        {
            Environment.SetEnvironmentVariable("PATH", poisonedPathDirectory + Path.PathSeparator + RemoveGlobalNpmBin(originalPath));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", "0");
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", artifactRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", GetSidecarEnvironmentRoot(environmentRoot));
            WriteOpenAICompatibleConfig(GetSidecarEnvironmentRoot(environmentRoot), provider.BaseUri);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", null);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", null);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", "1");

            _ = await AssertResolvedCustomOverrideSidecarAsync(artifactRoot, poisonedPathDirectory, environmentRoot, nameof(CustomSidecarArtifactAppendsVisibleContextHistoryWithoutProviderRequestAndNextPromptIncludesIt), AggregateToken);

            var configuration = new OpenCodeRuntimeConfiguration
            {
                WorkspacePath = repoRoot,
                PrivateSidecarStateRoot = GetSidecarEnvironmentRoot(environmentRoot),
                RestoreLatestAutosaveOnStart = false,
                PreferredModel = new OpenCodeModelSelection("test", "test-model"),
            };

            await using var session = await OpenCodeRuntime.StartSessionAsync(configuration, GetRuntimeStorageRoot(environmentRoot), cancellationToken: AggregateToken);
            var visibleContextSession = Assert.IsAssignableFrom<IOpenCodeVisibleContextSession>(session);
            var contextSentinel = $"OCA-VISIBLE-CONTEXT-{Guid.NewGuid():N}";
            var visiblePrompt = $"OCA visible follow-up prompt {Guid.NewGuid():N}";
            var payload = $"Generated visible context sentinel: {contextSentinel}";

            await visibleContextSession.AppendVisibleContextAsync(new OpenCodeVisibleContext(payload)
            {
                Label = "Live visible context provider proof",
            });

            await WaitUntilAsync(
                () => session.Messages.Any(message =>
                    message.Role == OpenCodeMessageRole.User
                    && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text.Contains(contextSentinel, StringComparison.Ordinal))),
                _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactAppendsVisibleContextHistoryWithoutProviderRequestAndNextPromptIncludesIt) + " stage", TimeSpan.FromSeconds(30)));
            await Task.Delay(TimeSpan.FromSeconds(2), AggregateToken);

            Assert.Equal(0, provider.RequestBodyCount);
            Assert.Equal(OpenCodeSessionState.Ready, session.State);
            Assert.True(session.Capabilities.SupportsVisibleContextHistory);
            var contextMessage = Assert.Single(session.Messages.Where(message =>
                message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text.Contains(contextSentinel, StringComparison.Ordinal))));
            Assert.Equal(OpenCodeMessageRole.User, contextMessage.Role);
            var contextPart = Assert.Single(contextMessage.Parts.OfType<OpenCodeTextMessagePart>());
            Assert.Equal("host_visible_context", contextPart.Metadata["source"]);
            Assert.Equal("Live visible context provider proof", contextPart.Metadata["label"]);
            Assert.Empty(contextMessage.Diagnostics);
            Assert.DoesNotContain(contextMessage.Parts, part => part is OpenCodeCompactionMessagePart);

            await session.SubmitAsync(visiblePrompt, AggregateToken);

            var providerBody = await provider.WaitForRequestBodyAsync(
                body => body.Contains(contextSentinel, StringComparison.Ordinal)
                        && body.Contains(visiblePrompt, StringComparison.Ordinal),
                _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactAppendsVisibleContextHistoryWithoutProviderRequestAndNextPromptIncludesIt) + " stage", TimeSpan.FromSeconds(60)), cancellationToken: AggregateToken);

            Assert.Contains(contextSentinel, providerBody, StringComparison.Ordinal);
            Assert.Contains(visiblePrompt, providerBody, StringComparison.Ordinal);
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", originalPath);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", originalDevLaunch);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", originalAssetRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", originalUpstreamRoot);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", originalConfigContent);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", originalConfig);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", originalDisableProjectConfig);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", originalEnvironmentRoot);

            try
            {
                Directory.Delete(poisonedPathDirectory, recursive: true);
            }
            catch
            {
            }

            TryDeleteDirectory(environmentRoot);

        }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task CustomSidecarArtifactExposesSemanticTranscriptRows()
    {
        _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactExposesSemanticTranscriptRows), AggregateSmokeDeadline);
        var artifactRoot = GetRequiredArtifactRoot(nameof(CustomSidecarArtifactExposesSemanticTranscriptRows));

        var repoRoot = FindRepoRoot();
        var poisonedPathDirectory = CreatePoisonedOpencodeDirectory();
        var environmentRoot = CreateTemporaryEnvironmentRoot(nameof(CustomSidecarArtifactExposesSemanticTranscriptRows));
        await using var provider = await OpenAICompatibleCaptureServer.StartAsync();
        var originalPath = Environment.GetEnvironmentVariable("PATH");
        var originalDevLaunch = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH");
        var originalAssetRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT");
        var originalUpstreamRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT");
        var originalConfigContent = Environment.GetEnvironmentVariable("OPENCODE_CONFIG_CONTENT");
        var originalConfig = Environment.GetEnvironmentVariable("OPENCODE_CONFIG");
        var originalDisableProjectConfig = Environment.GetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG");
        var originalEnvironmentRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT");

        try
        {
            Environment.SetEnvironmentVariable("PATH", poisonedPathDirectory + Path.PathSeparator + RemoveGlobalNpmBin(originalPath));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", "0");
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", artifactRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", GetSidecarEnvironmentRoot(environmentRoot));
            WriteOpenAICompatibleConfig(GetSidecarEnvironmentRoot(environmentRoot), provider.BaseUri);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", null);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", null);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", "1");

            _ = await AssertResolvedCustomOverrideSidecarAsync(artifactRoot, poisonedPathDirectory, environmentRoot, nameof(CustomSidecarArtifactExposesSemanticTranscriptRows), AggregateToken);

            var configuration = new OpenCodeRuntimeConfiguration
            {
                WorkspacePath = repoRoot,
                PrivateSidecarStateRoot = GetSidecarEnvironmentRoot(environmentRoot),
                RestoreLatestAutosaveOnStart = false,
                PreferredModel = new OpenCodeModelSelection("test", "test-model"),
            };

            await using var session = await OpenCodeRuntime.StartSessionAsync(configuration, GetRuntimeStorageRoot(environmentRoot), cancellationToken: AggregateToken);
            var prompt = $"OCA authoritative turn proof {Guid.NewGuid():N}";

            await session.SubmitAsync(prompt, AggregateToken);

            try
            {
                await provider.WaitForRequestBodyAsync(
                    body => body.Contains(prompt, StringComparison.Ordinal),
                    _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactExposesSemanticTranscriptRows) + " stage", TimeSpan.FromSeconds(60)), cancellationToken: AggregateToken);
            }
            catch (Xunit.Sdk.XunitException exception)
            {
                throw new Xunit.Sdk.XunitException($"{exception.Message}; {DescribeSession(session)}");
            }
            var historySession = Assert.IsAssignableFrom<IOpenCodeTranscriptHistorySession>(session);
            await WaitUntilAsync(() => session.State == OpenCodeSessionState.Ready, _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactExposesSemanticTranscriptRows) + " stage", TimeSpan.FromSeconds(60)));
            await WaitUntilAsync(
                () => session.Messages.Any(message =>
                    message.Role == OpenCodeMessageRole.User
                    && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text.Contains(prompt, StringComparison.Ordinal))),
                _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactExposesSemanticTranscriptRows) + " stage", TimeSpan.FromSeconds(30)));

            var userMessage = Assert.Single(session.Messages.Where(message =>
                message.Role == OpenCodeMessageRole.User
                && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text.Contains(prompt, StringComparison.Ordinal))));
            await WaitUntilAsync(
                () => historySession.TranscriptBaseline.CurrentRows.Any(row =>
                          row.Kind == OpenCodeTranscriptSemanticRowKind.Ordinary
                          && string.Equals(row.Message.Id, userMessage.Id, StringComparison.Ordinal))
                      && historySession.TranscriptBaseline.CurrentRows.Any(row =>
                          row.Kind == OpenCodeTranscriptSemanticRowKind.Final
                          && row.Message.Role == OpenCodeMessageRole.Assistant),
                _aggregateDeadline.Remaining(nameof(CustomSidecarArtifactExposesSemanticTranscriptRows) + " stage", TimeSpan.FromSeconds(30)),
                () =>
                {
                    var baseline = historySession.TranscriptBaseline;
                    return $"{DescribeSessionWithRefreshTrace(Assert.IsType<OpenCodeRuntimeSession>(session))}; Regions={baseline.Regions.Count}; SemanticRows={baseline.CurrentRows.Count}";
                });
            Assert.Contains(historySession.TranscriptBaseline.CurrentRows, row =>
                row.Kind == OpenCodeTranscriptSemanticRowKind.Final
                && row.Message.Role == OpenCodeMessageRole.Assistant);
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", originalPath);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", originalDevLaunch);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", originalAssetRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", originalUpstreamRoot);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_CONTENT", originalConfigContent);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG", originalConfig);
            Environment.SetEnvironmentVariable("OPENCODE_DISABLE_PROJECT_CONFIG", originalDisableProjectConfig);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT", originalEnvironmentRoot);

            try
            {
                Directory.Delete(poisonedPathDirectory, recursive: true);
            }
            catch
            {
            }

            TryDeleteDirectory(environmentRoot);

        }
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public void CurrentRidUsesExactLocalAssetMetadata()
    {
        Assert.True(OpenCodeRuntimeSidecarResolver.TryGetCurrentAsset(out var asset), "The supported runtime sidecar test requires known current-RID sidecar metadata.");

        Assert.False(string.IsNullOrWhiteSpace(asset.RuntimeIdentifier));
        Assert.False(string.IsNullOrWhiteSpace(asset.ExecutableName));
        Assert.Equal(OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion, OpenCodeRuntimeSidecarResolver.SelectedSidecarIdentity.DevVersion);
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public void SelectedSidecarIdentityIsExplicitAndExact()
    {
        var identity = OpenCodeRuntimeSidecarResolver.SelectedSidecarIdentity;

        Assert.Equal(OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion, identity.DevVersion);
        Assert.Equal(OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit, identity.ExpectedForkSourceCommit);
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public void OfficialAndArbitraryCustomVersionsAreRejectedByIdentityGate()
    {
        Assert.False(OpenCodeRuntimeSidecarResolver.IsCustomSidecarVersion("1.16.2"));
        Assert.False(OpenCodeRuntimeSidecarResolver.IsCustomSidecarVersion("v1.16.2"));
        Assert.False(OpenCodeRuntimeSidecarResolver.IsCustomSidecarVersion("1.16.2-avalonia.20260608.2"));
        Assert.False(OpenCodeRuntimeSidecarResolver.IsCustomSidecarVersion("1.16.2-avalonia.local-test"));
        Assert.False(OpenCodeRuntimeSidecarResolver.IsCustomSidecarVersion("1.16.2-avalonia.20260608.1"));

        Assert.True(OpenCodeRuntimeSidecarResolver.IsCustomSidecarVersion(OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion));
        Assert.Equal(
            OpenCodeRuntimeSidecarIdentityKind.Dev,
            OpenCodeRuntimeSidecarResolver.GetSelectedSidecarIdentityKind(OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion));
        Assert.Equal(
            OpenCodeRuntimeSidecarIdentityKind.Unsupported,
            OpenCodeRuntimeSidecarResolver.GetSelectedSidecarIdentityKind("1.16.2-avalonia.20260608.1"));
        Assert.Equal(
            OpenCodeRuntimeSidecarIdentityKind.Unsupported,
            OpenCodeRuntimeSidecarResolver.GetSelectedSidecarIdentityKind("1.16.2-avalonia.20260608.2"));
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public void ReleaseSidecarIdentityIsRejectedWithoutExecution()
    {
        using var directory = SidecarProvenanceTestDirectory.Create();
        Assert.True(OpenCodeRuntimeSidecarResolver.TryGetCurrentAsset(out var asset));

        Assert.Throws<InvalidOperationException>(() =>
            OpenCodeRuntimeSidecarResolver.ValidateSelectedSidecarProvenance(
                asset,
                directory.ExecutablePath,
                "1.16.2-avalonia.20260608.1",
                OpenCodeRuntimeSidecarIdentityKind.Unsupported));
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public void DevSidecarIdentityRequiresMatchingProvenanceStamp()
    {
        using var directory = SidecarProvenanceTestDirectory.Create();
        Assert.True(OpenCodeRuntimeSidecarResolver.TryGetCurrentAsset(out var asset));

        var missingStampError = Assert.Throws<InvalidOperationException>(() =>
            OpenCodeRuntimeSidecarResolver.ValidateSelectedSidecarProvenance(
                asset,
                directory.ExecutablePath,
                OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion,
                OpenCodeRuntimeSidecarIdentityKind.Dev));
        Assert.Contains("required provenance stamp", missingStampError.Message, StringComparison.OrdinalIgnoreCase);

        directory.WriteStamp(asset, OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion, executableHash: "stale");
        var staleStampError = Assert.Throws<InvalidOperationException>(() =>
            OpenCodeRuntimeSidecarResolver.ValidateSelectedSidecarProvenance(
                asset,
                directory.ExecutablePath,
                OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion,
                OpenCodeRuntimeSidecarIdentityKind.Dev));
        Assert.Contains("does not match", staleStampError.Message, StringComparison.OrdinalIgnoreCase);

        directory.WriteStamp(asset, OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion, directory.ExecutableSha256);
        OpenCodeRuntimeSidecarResolver.ValidateSelectedSidecarProvenance(
            asset,
            directory.ExecutablePath,
            OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion,
            OpenCodeRuntimeSidecarIdentityKind.Dev);
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public void ManagedWslDevSidecarRequiresStampAndHashProvenanceOutput()
    {
        var asset = new OpenCodeRuntimeSidecarAsset("linux-x64", "opencode-linux-x64-baseline.tar.gz", "opencode");

        var exception = Assert.Throws<InvalidOperationException>(() =>
            OpenCodeRuntimeSidecarResolver.ValidateManagedWslProvenanceOutput(
                asset,
                "Ubuntu",
                "/home/operator/opencode",
                "/home/operator/opencode-dev-sidecar.stamp.json",
                OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion,
                "__OCA_STAMP_MISSING__",
                OpenCodeRuntimeSidecarIdentityKind.Dev));

        Assert.Contains("required provenance stamp", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("version string validation alone is not accepted", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public void ManagedWslProvenanceOutputRequiresActualExecutableHash()
    {
        var asset = new OpenCodeRuntimeSidecarAsset("linux-x64", "opencode-linux-x64-baseline.tar.gz", "opencode");
        var stamp = CreateExactProvenanceStamp(asset, OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion, "ABC123");

        var exception = Assert.Throws<InvalidOperationException>(() =>
            OpenCodeRuntimeSidecarResolver.ValidateManagedWslProvenanceOutput(
                asset,
                "Ubuntu",
                "/home/operator/opencode",
                "/home/operator/opencode-dev-sidecar.stamp.json",
                OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion,
                $"__OCA_STAMP_PRESENT__\n{Convert.ToBase64String(Encoding.UTF8.GetBytes(stamp))}\n__OCA_SHA256__\nDEF456\n",
                OpenCodeRuntimeSidecarIdentityKind.Dev));

        Assert.Contains("does not match", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public void ManagedWslProvenanceOutputAcceptsMatchingStampAndHash()
    {
        var asset = new OpenCodeRuntimeSidecarAsset("linux-x64", "opencode-linux-x64-baseline.tar.gz", "opencode");
        var executableHash = "ABC123";
        var stamp = CreateExactProvenanceStamp(asset, OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion, executableHash);
        var installedStampBytes = Encoding.UTF8.GetBytes(stamp + "\n");

        var provenance = OpenCodeRuntimeSidecarResolver.ValidateManagedWslProvenanceOutput(
            asset,
            "Ubuntu",
            "/home/operator/opencode",
            "/home/operator/opencode-dev-sidecar.stamp.json",
            OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion,
            $"__OCA_STAMP_PRESENT__\n{Convert.ToBase64String(installedStampBytes)}\n__OCA_SHA256__\n{executableHash.ToLowerInvariant()}\n",
            OpenCodeRuntimeSidecarIdentityKind.Dev);

        Assert.True(provenance.StampSourceMatched);
        Assert.True(provenance.ExecutableHashMatched);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(installedStampBytes)), provenance.StampSha256);
    }

    [Fact]
    public async Task CaptureServerDisposalCancelsHeldResponseAndDrainsHandler()
    {
        var server = await OpenAICompatibleCaptureServer.StartAsync();
        var (entered, _) = server.HoldResponses();
        using var client = new HttpClient { BaseAddress = server.BaseUri, Timeout = Timeout.InfiniteTimeSpan };
        var request = client.GetAsync("v1/models");
        await entered.WaitAsync(TimeSpan.FromSeconds(2));

        await server.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(6));

        Assert.Equal(0, server.ActiveHandlerCount);
        try
        {
            using var _ = await request.WaitAsync(TimeSpan.FromSeconds(2));
        }
        catch (HttpRequestException)
        {
        }
        catch (TaskCanceledException)
        {
        }
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task SidecarGitlinkMatchesResolverExpectedCommit()
    {
        var repoRoot = FindRepoRoot();
        var recordedGitlink = await ReadRecordedOpencodeGitlinkAsync(repoRoot);

        Assert.True(
            string.Equals(recordedGitlink, OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit, StringComparison.Ordinal),
            $"Resolver ExpectedForkSourceCommit '{OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit}' must match parent repo gitlink '{recordedGitlink}' from `git rev-parse HEAD:upstream/opencode`.");
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task ResolverFailsClosedWhenNoCustomSidecarIsAvailable()
    {
        var originalDevLaunch = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH");
        var originalAssetRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT");

        try
        {
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", "0");
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", null);

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => OpenCodeRuntimeSidecarResolver.ResolveAsync(CancellationToken.None));
            Assert.Contains("No exact stamped OpenCodeAvalonia dev sidecar", exception.Message, StringComparison.Ordinal);
            Assert.Contains(OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion, exception.Message, StringComparison.Ordinal);
            Assert.Contains(OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit, exception.Message, StringComparison.Ordinal);
        }
        finally
        {
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", originalDevLaunch);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", originalAssetRoot);
        }
    }

    private static string FindRepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "OpenCodeAvalonia.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not locate the repository root.");
    }

    private static async Task<string> ReadRecordedOpencodeGitlinkAsync(string repoRoot)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = "git",
            WorkingDirectory = repoRoot,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        startInfo.ArgumentList.Add("rev-parse");
        startInfo.ArgumentList.Add("HEAD:upstream/opencode");

        var result = await BoundedTestProcess.RunAsync(
            startInfo,
            TimeSpan.FromSeconds(10),
            "git rev-parse HEAD:upstream/opencode sidecar gitlink guard").ConfigureAwait(false);
        var output = result.StandardOutput.Trim();
        var error = result.StandardError.Trim();
        Assert.True(
            result.ExitCode == 0,
            $"`git rev-parse HEAD:upstream/opencode` failed with exit code {result.ExitCode}. Output: {output} Error: {error}".Trim());
        Assert.False(string.IsNullOrWhiteSpace(output), "`git rev-parse HEAD:upstream/opencode` returned an empty gitlink.");

        return output;
    }

    private static string GetRequiredArtifactRoot(string testName)
    {
        var artifactRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT");
        Assert.False(
            string.IsNullOrWhiteSpace(artifactRoot),
            $"{testName} requires OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT. Build the DebugHost first so the current-RID app-local sidecar is present, then set OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT to that native directory or exact executable path.");

        var fullArtifactRoot = Path.GetFullPath(artifactRoot!);
        Assert.True(
            Directory.Exists(fullArtifactRoot) || File.Exists(fullArtifactRoot),
            $"{testName} requires OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT to point at an existing artifact root directory or exact executable path: '{fullArtifactRoot}'.");

        return fullArtifactRoot;
    }

    private static async Task<OpenCodeResolvedRuntimeSidecar> AssertResolvedCustomOverrideSidecarAsync(
        string artifactRoot,
        string poisonedPathDirectory,
        string environmentRoot,
        string testName,
        CancellationToken cancellationToken)
    {
        Assert.True(
            OpenCodeRuntimeSidecarResolver.TryGetCurrentAsset(out var currentAsset),
            $"{testName} requires known current-RID sidecar metadata.");

        var resolvedSidecar = await OpenCodeRuntimeSidecarResolver.ResolveAsync(GetSidecarEnvironmentRoot(environmentRoot), cancellationToken);
        Assert.Equal(currentAsset.RuntimeIdentifier, resolvedSidecar.Asset.RuntimeIdentifier);
        Assert.True(
            OpenCodeRuntimeSidecarResolver.IsCustomSidecarVersion(resolvedSidecar.Version),
            $"{testName} resolved sidecar version '{resolvedSidecar.Version}', but RuntimeSidecar proof requires exact stamped dev version '{OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion}'.");
        Assert.Equal(OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion, resolvedSidecar.Version);
        Assert.Equal(OpenCodeRuntimeSidecarIdentityKind.Dev, resolvedSidecar.IdentityKind);
        Assert.True(File.Exists(resolvedSidecar.ExecutablePath), $"Resolved sidecar executable does not exist: '{resolvedSidecar.ExecutablePath}'.");
        AssertPathComesFromArtifactRoot(resolvedSidecar.ExecutablePath, artifactRoot);
        Assert.StartsWith("override custom sidecar", resolvedSidecar.Description, StringComparison.Ordinal);
        Assert.DoesNotContain(poisonedPathDirectory, resolvedSidecar.ExecutablePath, StringComparison.OrdinalIgnoreCase);
        Assert.False(
            resolvedSidecar.ExecutablePath.Contains(
                Path.Combine("upstream", "opencode"),
                StringComparison.OrdinalIgnoreCase),
            $"RuntimeSidecar proof must use the built sidecar artifact, not upstream/opencode source launch: '{resolvedSidecar.ExecutablePath}'.");

        return resolvedSidecar;
    }

    private static string CreatePoisonedOpencodeDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), "OpenCodeAvalonia", "poison-opencode", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var fileName = OperatingSystem.IsWindows() ? "opencode.cmd" : "opencode";
        var filePath = Path.Combine(directory, fileName);
        if (OperatingSystem.IsWindows())
        {
            File.WriteAllText(filePath, "@echo off\r\necho poisoned opencode\r\nexit /b 42\r\n");
        }
        else
        {
            File.WriteAllText(filePath, "#!/bin/sh\necho poisoned opencode\nexit 42\n");
            File.SetUnixFileMode(
                filePath,
                UnixFileMode.UserRead
                | UnixFileMode.UserWrite
                | UnixFileMode.UserExecute
                | UnixFileMode.GroupRead
                | UnixFileMode.GroupExecute
                | UnixFileMode.OtherRead
                | UnixFileMode.OtherExecute);
        }

        return directory;
    }

    private static string RemoveGlobalNpmBin(string? path)
    {
        var npmBin = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "npm");
        return string.Join(
            Path.PathSeparator,
            (path ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(segment => !string.Equals(segment, npmBin, StringComparison.OrdinalIgnoreCase)));
    }

    private static string CreateTemporaryWorkspace(string testName)
    {
        var directory = Path.Combine(Path.GetTempPath(), "OpenCodeAvalonia", "runtime-smoke-workspaces", testName, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }

    private static string CreateTemporaryEnvironmentRoot(string testName)
    {
        var directory = Path.Combine(Path.GetTempPath(), "OpenCodeAvalonia", "runtime-smoke-environments", testName, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        File.WriteAllText(
            Path.Combine(directory, "environment-metadata.json"),
            "{\"schemaVersion\":1,\"installId\":\"runtime-smoke\"}");
        Directory.CreateDirectory(GetRuntimeStorageRoot(directory));
        Directory.CreateDirectory(GetSidecarEnvironmentRoot(directory));
        return directory;
    }

    private static string GetRuntimeStorageRoot(string environmentRoot)
    {
        return Path.Combine(environmentRoot, "runtime-storage");
    }

    private static string GetSidecarEnvironmentRoot(string environmentRoot)
    {
        return Path.Combine(environmentRoot, "sidecar-state");
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch
        {
        }
    }

    private static async Task WaitUntilAsync(Func<bool> predicate, TimeSpan timeout, Func<string>? describeFailure = null)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (predicate())
            {
                return;
            }

            await Task.Delay(250);
        }

        var details = describeFailure is null ? string.Empty : " " + describeFailure();
        Assert.True(predicate(), "Condition was not met before the timeout elapsed." + details);
    }

    private static async Task WaitForSessionConditionAsync(
        IOpenCodeSession session,
        Func<bool> predicate,
        TimeSpan timeout,
        Func<string>? describeFailure = null)
    {
        if (predicate())
        {
            return;
        }

        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        EventHandler<OpenCodeSessionChangedEventArgs>? handler = null;
        handler = (_, _) =>
        {
            if (predicate())
            {
                completion.TrySetResult();
            }
        };
        session.Changed += handler;
        try
        {
            if (predicate())
            {
                return;
            }

            try
            {
                await completion.Task.WaitAsync(timeout);
            }
            catch (TimeoutException)
            {
                var details = describeFailure is null ? string.Empty : " " + describeFailure();
                throw new Xunit.Sdk.XunitException("Session condition was not met before the timeout elapsed." + details);
            }
        }
        finally
        {
            session.Changed -= handler;
        }
    }

    private static HttpClient CreateSidecarHttpClient(
        Uri endpoint,
        OpenCodeSidecarConnectionCredentials? credentials,
        string workspace)
    {
        var client = new HttpClient
        {
            BaseAddress = endpoint,
            Timeout = TimeSpan.FromSeconds(10),
        };
        OpenCodeSidecarConnectionSecurity.ApplyAuthorization(client, credentials);
        client.DefaultRequestHeaders.Add("x-opencode-directory", Uri.EscapeDataString(Path.GetFullPath(workspace)));
        return client;
    }

    private static async Task AppendNoReplyMessagesAsync(
        HttpClient client,
        string sessionId,
        int count,
        CancellationToken cancellationToken)
    {
        var path = $"/session/{Uri.EscapeDataString(sessionId)}/message";
        for (var index = 0; index < count; index++)
        {
            var json = JsonSerializer.Serialize(new
            {
                model = new { providerID = "test", modelID = "test-model" },
                agent = "general",
                noReply = true,
                parts = new[] { new { type = "text", text = $"artifact paginator seed {index}" } },
            });
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var response = await client.PostAsync(path, content, cancellationToken).ConfigureAwait(false);
            Assert.True(
                response.IsSuccessStatusCode,
                $"Selected sidecar rejected no-reply paginator seed {index}; status was {(int)response.StatusCode} {response.StatusCode}.");
        }
    }

    private static async Task AssertPersistedToolCallsUniqueAndTerminalAsync(
        HttpClient client,
        string sessionId,
        int expectedCount,
        CancellationToken cancellationToken)
    {
        using var response = await client.GetAsync(
            $"/session/{Uri.EscapeDataString(sessionId)}/message?limit=100",
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        var tools = document.RootElement
            .EnumerateArray()
            .SelectMany(static message => message.GetProperty("parts").EnumerateArray())
            .Where(static part => string.Equals(part.GetProperty("type").GetString(), "tool", StringComparison.Ordinal))
            .Select(static part => new
            {
                CallId = part.GetProperty("callID").GetString(),
                Status = part.GetProperty("state").GetProperty("status").GetString(),
            })
            .ToArray();

        Assert.Equal(expectedCount, tools.Length);
        Assert.All(tools, static tool => Assert.False(string.IsNullOrWhiteSpace(tool.CallId)));
        Assert.All(tools.GroupBy(static tool => tool.CallId, StringComparer.Ordinal), static group => Assert.Single(group));
        Assert.DoesNotContain(tools, static tool => tool.Status is "pending" or "running");
    }

    private static async Task AssertMessagePaginationWithoutActiveTaskAsync(
        HttpClient client,
        string scenarioName,
        CancellationToken cancellationToken)
    {
        using var createResponse = await client.PostAsJsonAsync(
            "/session",
            new { title = $"{scenarioName} pagination" },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, createResponse.StatusCode);
        using var created = JsonDocument.Parse(await createResponse.Content.ReadAsStringAsync(cancellationToken));
        var sessionId = created.RootElement.GetProperty("id").GetString();
        Assert.False(string.IsNullOrWhiteSpace(sessionId));

        await AppendNoReplyMessagesAsync(client, sessionId!, count: 101, cancellationToken);
        using var firstPage = await client.GetAsync(
            $"/session/{Uri.EscapeDataString(sessionId!)}/message?limit=100",
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, firstPage.StatusCode);
        Assert.True(firstPage.Headers.TryGetValues("X-Next-Cursor", out var cursors));
        Assert.Single(cursors);
    }

    private static async Task AssertRejectedWithoutAuthenticationAsync(
        HttpClient client,
        HttpMethod method,
        string path,
        CancellationToken cancellationToken,
        HttpCompletionOption completionOption = HttpCompletionOption.ResponseContentRead)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(TimeSpan.FromSeconds(10));
        using var request = new HttpRequestMessage(method, path);
        using var response = await client.SendAsync(request, completionOption, cts.Token).ConfigureAwait(false);
        Assert.True(
            response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden,
            $"Selected sidecar did not enforce Basic auth for unauthenticated {method} {path}; status was {(int)response.StatusCode} {response.StatusCode}.");
    }

    private static async Task AssertSuccessfulAuthenticatedRequestAsync(
        HttpClient client,
        HttpMethod method,
        string path,
        CancellationToken cancellationToken,
        HttpCompletionOption completionOption = HttpCompletionOption.ResponseContentRead)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(TimeSpan.FromSeconds(10));
        using var request = new HttpRequestMessage(method, path);
        using var response = await client.SendAsync(request, completionOption, cts.Token).ConfigureAwait(false);
        Assert.True(
            response.IsSuccessStatusCode,
            $"Authenticated {method} {path} should succeed against the selected sidecar; status was {(int)response.StatusCode} {response.StatusCode}.");
    }

    private static string CreateWorkspaceEchoCommand(string sentinel, string requiredFileName)
    {
        return OperatingSystem.IsWindows()
            ? $"if exist \"{requiredFileName}\" echo {sentinel}"
            : $"test -f './{requiredFileName}' && printf '%s\\n' '{sentinel}'";
    }

    private static bool SessionContainsToolOutput(IOpenCodeSession session, string expected)
    {
        return session.Messages.Any(message => MessageContainsToolOutput(message, expected))
               || session.ToolActivities.Any(activity => ActivityContainsText(activity, expected));
    }

    private static bool MessageContainsText(OpenCodeMessage message, string expected)
    {
        return message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text.Contains(expected, StringComparison.Ordinal));
    }

    private static bool MessageContainsToolOutput(OpenCodeMessage message, string expected)
    {
        return message.Parts.OfType<OpenCodeToolMessagePart>().Any(part =>
            Contains(part.Title, expected)
            || Contains(part.Summary, expected)
            || Contains(part.ErrorText, expected)
            || Contains(part.Input, expected)
            || part.Details.Values.Any(value => Contains(value, expected)));
    }

    private static bool ActivityContainsText(OpenCodeToolActivity activity, string expected)
    {
        return Contains(activity.Title, expected) || Contains(activity.Summary, expected);
    }

    private static string DescribeSession(IOpenCodeSession session)
    {
        return $"SessionId={session.SessionId}; State={session.State}; Status={session.StatusText}; LastError={session.LastError ?? "<none>"}; Messages={session.Messages.Count}; Tools={session.ToolActivities.Count}";
    }

    private static int GetAuthoritativeInteractionRevisionCount(OpenCodeRuntimeSession session)
    {
        var field = typeof(OpenCodeRuntimeSession).GetField(
            "_interactionRequestRevisions",
            BindingFlags.Instance | BindingFlags.NonPublic);
        var revisions = Assert.IsAssignableFrom<System.Collections.IDictionary>(field?.GetValue(session));
        return revisions.Count;
    }

    private static string DescribeSessionWithRefreshTrace(OpenCodeRuntimeSession session)
    {
        var diagnostics = session.ExportDiagnosticSnapshot();
        var refreshes = diagnostics.Refreshes
            .OrderBy(static summary => summary.Sequence)
            .TakeLast(8)
            .Select(static summary => $"{summary.Sequence}:{summary.Phase}:{summary.RequestedKind}:{summary.MessagesBefore}>{summary.MessagesAfter}:{summary.Error ?? "-"}");
        var events = diagnostics.Events
            .Where(static entry => entry.Kind == "refresh")
            .OrderBy(static entry => entry.Sequence)
            .TakeLast(12)
            .Select(static entry => $"{entry.Sequence}:{entry.Kind}:{entry.Action}:{entry.QueuedRefreshKind ?? "-"}");
        return $"{DescribeSession(session)}; Refreshes=[{string.Join('|', refreshes)}]; Events=[{string.Join('|', events)}]";
    }

    private static bool Contains(string? value, string expected)
    {
        return value?.Contains(expected, StringComparison.Ordinal) == true;
    }

    private static string BuildAsciiPayload(string sentinelPrefix, int byteCount)
    {
        var sentinel = $"{sentinelPrefix}-{Guid.NewGuid():N}";
        Assert.True(sentinel.Length < byteCount);
        return sentinel + new string('A', byteCount - sentinel.Length);
    }

    private static string BuildOpenAICompatibleConfig(Uri baseUri, int buildSteps = 1)
    {
        var model = new Dictionary<string, object?>
        {
            ["id"] = "test-model",
            ["name"] = "Test Model",
            ["attachment"] = false,
            ["reasoning"] = false,
            ["temperature"] = false,
            ["tool_call"] = true,
            ["release_date"] = "2026-04-27",
            ["limit"] = new Dictionary<string, object?> { ["context"] = 100000, ["output"] = 10000 },
            ["cost"] = new Dictionary<string, object?> { ["input"] = 0, ["output"] = 0 },
            ["options"] = new Dictionary<string, object?>(),
        };

        var config = new Dictionary<string, object?>
        {
            ["$schema"] = "https://opencode.ai/config.json",
            ["enabled_providers"] = new[] { "test" },
            ["model"] = "test/test-model",
            ["small_model"] = "test/test-model",
            ["default_agent"] = "build",
            ["provider"] = new Dictionary<string, object?>
            {
                ["test"] = new Dictionary<string, object?>
                {
                    ["name"] = "Test",
                    ["id"] = "test",
                    ["api"] = new Uri(baseUri, "v1").ToString().TrimEnd('/'),
                    ["env"] = Array.Empty<string>(),
                    ["npm"] = "@ai-sdk/openai-compatible",
                    ["models"] = new Dictionary<string, object?> { ["test-model"] = model },
                    ["options"] = new Dictionary<string, object?>
                    {
                        ["apiKey"] = "test-key",
                        ["baseURL"] = new Uri(baseUri, "v1").ToString().TrimEnd('/'),
                    },
                },
            },
            ["agent"] = new Dictionary<string, object?>
            {
                ["build"] = new Dictionary<string, object?>
                {
                    ["model"] = "test/test-model",
                    ["steps"] = buildSteps,
                },
            },
        };

        return JsonSerializer.Serialize(config);
    }

    private static void WriteOpenAICompatibleConfig(string sidecarEnvironmentRoot, Uri baseUri, int buildSteps = 1)
    {
        var configDirectory = Path.Combine(sidecarEnvironmentRoot, "config");
        Directory.CreateDirectory(configDirectory);
        File.WriteAllText(
            Path.Combine(configDirectory, "opencode.json"),
            BuildOpenAICompatibleConfig(baseUri, buildSteps),
            Encoding.UTF8);
    }

    private static void WriteProviderCatalogParityConfig(string sidecarEnvironmentRoot)
    {
        var configDirectory = Path.Combine(sidecarEnvironmentRoot, "config");
        Directory.CreateDirectory(configDirectory);
        File.WriteAllText(
            Path.Combine(configDirectory, "opencode.json"),
            JsonSerializer.Serialize(new Dictionary<string, object?>
            {
                ["$schema"] = "https://opencode.ai/config.json",
                ["enabled_providers"] = new[] { "runtime-catalog" },
                ["model"] = "runtime-catalog/no-context",
                ["provider"] = new Dictionary<string, object?>
                {
                    ["runtime-catalog"] = new Dictionary<string, object?>
                    {
                        ["name"] = "Runtime Catalog",
                        ["npm"] = "@ai-sdk/openai-compatible",
                        ["env"] = Array.Empty<string>(),
                        ["options"] = new Dictionary<string, object?>
                        {
                            ["apiKey"] = "fixture-key",
                            ["baseURL"] = "http://127.0.0.1:1/v1",
                        },
                        ["models"] = new Dictionary<string, object?>
                        {
                            ["no-context"] = new Dictionary<string, object?>
                            {
                                ["name"] = "No Context",
                                ["reasoning"] = true,
                                ["tool_call"] = true,
                            },
                            ["known-context"] = new Dictionary<string, object?>
                            {
                                ["name"] = "Known Context",
                                ["tool_call"] = true,
                                ["limit"] = new Dictionary<string, object?>
                                {
                                    ["context"] = 64_000,
                                    ["output"] = 4_096,
                                },
                            },
                        },
                    },
                },
            }),
            Encoding.UTF8);
    }

    private static void AssertPathComesFromArtifactRoot(string executablePath, string artifactRoot)
    {
        var fullExecutablePath = NormalizePath(executablePath);
        var fullArtifactRoot = NormalizePath(artifactRoot);
        if (File.Exists(artifactRoot))
        {
            Assert.Equal(fullArtifactRoot, fullExecutablePath);
            return;
        }

        Assert.StartsWith(fullArtifactRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar, fullExecutablePath, StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizePath(string path)
    {
        var fullPath = Path.GetFullPath(path);
        return OperatingSystem.IsWindows() ? fullPath.ToUpperInvariant() : fullPath;
    }

    private static string CreateExactProvenanceStamp(OpenCodeRuntimeSidecarAsset asset, string version, string executableHash)
    {
        var sha = new string('a', 64);
        var identity = new Dictionary<string, object?>
        {
            ["schemaVersion"] = 1,
            ["devVersion"] = version,
            ["runtimeIdentifier"] = asset.RuntimeIdentifier,
            ["configuration"] = "Debug",
            ["parentGitlink"] = OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit,
            ["upstreamCommit"] = OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit,
            ["upstreamPackageVersion"] = "test",
            ["distName"] = "opencode-test",
            ["executableName"] = asset.ExecutableName,
            ["installCommand"] = "test install",
            ["buildCommand"] = "test build",
            ["normalization"] = new Dictionary<string, object?>
            {
                ["sourceLockSha256"] = sha,
                ["planFingerprint"] = sha,
                ["pins"] = Array.Empty<object>(),
                ["sourceManifests"] = Array.Empty<object>(),
                ["changedFiles"] = Array.Empty<object>(),
                ["normalizerSourceSha256"] = sha,
            },
            ["inputs"] = new Dictionary<string, object?>
            {
                ["rootPackageJsonSha256"] = sha,
                ["opencodePackageJsonSha256"] = sha,
                ["bunLockSha256"] = sha,
                ["upstreamBuildScriptSha256"] = sha,
                ["ensureScriptSha256"] = sha,
                ["ensureToolProjectSha256"] = sha,
            },
        };
        var identityJson = JsonSerializer.Serialize(identity);
        return JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["schemaVersion"] = 1,
            ["identity"] = identity,
            ["identityHash"] = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identityJson))),
            ["appLocal"] = new Dictionary<string, object?>
            {
                ["executableSha256"] = executableHash,
            },
        });
    }

    private sealed class SidecarProvenanceTestDirectory : IDisposable
    {
        private SidecarProvenanceTestDirectory(string directoryPath, string executablePath)
        {
            DirectoryPath = directoryPath;
            ExecutablePath = executablePath;
        }

        public string DirectoryPath { get; }

        public string ExecutablePath { get; }

        public string ExecutableSha256
        {
            get
            {
                using var stream = File.OpenRead(ExecutablePath);
                return Convert.ToHexString(SHA256.HashData(stream));
            }
        }

        public static SidecarProvenanceTestDirectory Create()
        {
            var directoryPath = Path.Combine(AppContext.BaseDirectory, "sidecar-provenance-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directoryPath);
            var executableName = OperatingSystem.IsWindows() ? "opencode.exe" : "opencode";
            var executablePath = Path.Combine(directoryPath, executableName);
            File.WriteAllText(executablePath, "selected sidecar provenance test executable");
            return new SidecarProvenanceTestDirectory(directoryPath, executablePath);
        }

        public void WriteStamp(OpenCodeRuntimeSidecarAsset asset, string version, string executableHash)
        {
            File.WriteAllText(
                Path.Combine(DirectoryPath, "opencode-dev-sidecar.stamp.json"),
                CreateExactProvenanceStamp(asset, version, executableHash));
        }

        public void Dispose()
        {
            try
            {
                Directory.Delete(DirectoryPath, recursive: true);
            }
            catch
            {
            }
        }
    }

    private static object? GetPrivateField(OpenCodeRuntimeSession session, string fieldName)
    {
        var field = typeof(OpenCodeRuntimeSession).GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        return field!.GetValue(session);
    }

    private static Task InvokeRefreshAllAsync(
        OpenCodeRuntimeSession session,
        OpenCodeSessionChangeKind kind,
        CancellationToken cancellationToken)
    {
        var method = Assert.Single(typeof(OpenCodeRuntimeSession)
            .GetMethods(BindingFlags.Instance | BindingFlags.NonPublic)
            .Where(candidate =>
                candidate.Name == "RefreshAllAsync"
                && candidate.ReturnType == typeof(Task)
                && candidate.GetParameters().Length == 10));
        return Assert.IsAssignableFrom<Task>(method!.Invoke(
            session,
            new object?[]
            {
                kind,
                cancellationToken,
                "manual-refresh",
                true,
                Type.Missing,
                Type.Missing,
                Type.Missing,
                Type.Missing,
                Type.Missing,
                Type.Missing,
            }));
    }

    private static async Task WaitForSidecarTranscriptTextAsync(
        HttpClient client,
        string sessionId,
        string expectedText,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            var json = await client.GetStringAsync(
                $"/session/{Uri.EscapeDataString(sessionId)}/message?limit=50",
                cancellationToken);
            if (json.Contains(expectedText, StringComparison.Ordinal))
            {
                return;
            }

            await Task.Delay(100, cancellationToken);
        }

        throw new Xunit.Sdk.XunitException($"Timed out waiting for exact sidecar transcript text '{expectedText}'.");
    }

    private sealed class OpenAICompatibleCaptureServer : IAsyncDisposable
    {
        private readonly HttpListener _listener;
        private readonly CancellationTokenSource _cts = new();
        private static readonly TimeSpan HandlerCleanupTimeout = TimeSpan.FromSeconds(5);
        private readonly List<string> _requestBodies = [];
        private readonly object _sync = new();
        private readonly HashSet<HttpListenerContext> _activeContexts = [];
        private readonly HashSet<Task> _handlerTasks = [];
        private readonly Task _loopTask;
        private TaskCompletionSource? _responseGateEntered;
        private TaskCompletionSource? _releaseResponses;
        private bool _disposed;
        private string? _delayedBodyNeedle;
        private TimeSpan _delayedChatCompletionDuration;
        private string? _reasoningBodyNeedle;
        private TaskParityProviderScript? _taskParityScript;
        private ReadPermissionProviderScript? _readPermissionScript;
        private UnknownFinishProviderScript? _unknownFinishScript;

        private OpenAICompatibleCaptureServer(HttpListener listener, Uri baseUri)
        {
            _listener = listener;
            BaseUri = baseUri;
            _loopTask = Task.Run(RunAsync);
        }

        public Uri BaseUri { get; }

        public bool CompactionTaskProof { get; set; }
        public string? RetryOutcome { get; set; }
        public int RetryRequests;
        public TaskCompletionSource RetryPartialObserved { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int CompactionChildRequests;
        public int CompactionParentRequests;

        public int RequestBodyCount
        {
            get
            {
                lock (_sync)
                {
                    return _requestBodies.Count;
                }
            }
        }

        public string RetryRequestShape
        {
            get
            {
                lock (_sync)
                {
                    var titles = _requestBodies.Count(body => body.Contains("Generate a title", StringComparison.Ordinal));
                    var next = _requestBodies.Count(body => !body.Contains("Generate a title", StringComparison.Ordinal)
                        && body.Contains("next independent prompt", StringComparison.Ordinal));
                    return $"provider-title={titles}; provider-initial={RetryRequests}; provider-next={next}; active-handlers={_handlerTasks.Count}";
                }
            }
        }

        public int ActiveHandlerCount
        {
            get
            {
                lock (_sync)
                {
                    return _handlerTasks.Count;
                }
            }
        }

        public (Task Entered, TaskCompletionSource Release) HoldResponses()
        {
            lock (_sync)
            {
                _responseGateEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                _releaseResponses = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                return (_responseGateEntered.Task, _releaseResponses);
            }
        }

        public void DelayChatCompletionForBodyContaining(string bodyNeedle, TimeSpan delay)
        {
            lock (_sync)
            {
                _delayedBodyNeedle = bodyNeedle;
                _delayedChatCompletionDuration = delay;
            }
        }

        public void EmitReasoningForBodyContaining(string bodyNeedle)
        {
            lock (_sync)
            {
                _reasoningBodyNeedle = bodyNeedle;
            }
        }

        public TaskParityProviderScript ConfigureTaskParityProof(
            string freshParentPrompt,
            string freshChildPrompt,
            string resumeParentPrompt,
            string resumeChildPrompt)
        {
            var script = new TaskParityProviderScript(
                freshParentPrompt,
                freshChildPrompt,
                resumeParentPrompt,
                resumeChildPrompt);
            lock (_sync)
            {
                _taskParityScript = script;
            }

            return script;
        }

        public void ConfigureReadPermissionProof(
            string stopPrompt,
            string advancePrompt,
            IReadOnlyList<string> stopPaths,
            IReadOnlyList<string> advancePaths)
        {
            lock (_sync)
            {
                _readPermissionScript = new ReadPermissionProviderScript(stopPrompt, advancePrompt, stopPaths, advancePaths);
            }
        }

        public UnknownFinishProviderScript ConfigureUnknownFinishProof(string prompt)
        {
            var script = new UnknownFinishProviderScript(prompt);
            lock (_sync)
            {
                _unknownFinishScript = script;
            }

            return script;
        }

        public static Task<OpenAICompatibleCaptureServer> StartAsync()
        {
            var port = GetFreeTcpPort();
            var uri = new Uri($"http://127.0.0.1:{port}/");
            var listener = new HttpListener();
            listener.Prefixes.Add(uri.ToString());
            listener.Start();
            return Task.FromResult(new OpenAICompatibleCaptureServer(listener, uri));
        }

        public async Task<string> WaitForRequestBodyAsync(
            Func<string, bool> predicate,
            TimeSpan timeout,
            CancellationToken cancellationToken = default)
        {
            var deadline = DateTime.UtcNow + timeout;
            while (DateTime.UtcNow < deadline)
            {
                lock (_sync)
                {
                    var match = _requestBodies.FirstOrDefault(predicate);
                    if (match is not null)
                    {
                        return match;
                    }
                }

                await Task.Delay(100, cancellationToken);
            }

            int captured;
            lock (_sync)
            {
                captured = _requestBodies.Count;
            }

            throw new Xunit.Sdk.XunitException($"Timed out waiting for matching provider request. Captured {captured} request(s); request bodies omitted.");
        }

        public async ValueTask DisposeAsync()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _cts.Cancel();
            _listener.Stop();
            _listener.Close();

            HttpListenerContext[] contexts;
            lock (_sync)
            {
                contexts = _activeContexts.ToArray();
            }
            foreach (var context in contexts)
            {
                try
                {
                    context.Request.InputStream.Close();
                    context.Response.Abort();
                }
                catch
                {
                }
            }

            await _loopTask.WaitAsync(HandlerCleanupTimeout).ConfigureAwait(false);
            Task[] handlers;
            lock (_sync)
            {
                handlers = _handlerTasks.ToArray();
            }
            try
            {
                await Task.WhenAll(handlers).WaitAsync(HandlerCleanupTimeout).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (_cts.IsCancellationRequested)
            {
            }
            catch (TimeoutException exception)
            {
                throw new TimeoutException(
                    $"OpenAI capture server handler cleanup exceeded {HandlerCleanupTimeout}; {ActiveHandlerCount} handler(s) remain active.",
                    exception);
            }
            finally
            {
                _cts.Dispose();
            }
        }

        private async Task RunAsync()
        {
            while (!_cts.IsCancellationRequested)
            {
                HttpListenerContext context;
                try
                {
                    context = await _listener.GetContextAsync().ConfigureAwait(false);
                }
                catch when (_cts.IsCancellationRequested || !_listener.IsListening)
                {
                    return;
                }

                StartHandler(context);
            }
        }

        private void StartHandler(HttpListenerContext context)
        {
            Task handler;
            lock (_sync)
            {
                _activeContexts.Add(context);
                handler = Task.Run(() => HandleAsync(context));
                _handlerTasks.Add(handler);
            }

            _ = handler.ContinueWith(
                completed =>
                {
                    lock (_sync)
                    {
                        _activeContexts.Remove(context);
                        _handlerTasks.Remove(completed);
                    }
                },
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        }

        private async Task HandleAsync(HttpListenerContext context)
        {
            try
            {
                using var reader = new StreamReader(context.Request.InputStream, context.Request.ContentEncoding ?? Encoding.UTF8);
                var body = await reader.ReadToEndAsync(_cts.Token).ConfigureAwait(false);
                if (!string.IsNullOrWhiteSpace(body))
                {
                    lock (_sync)
                    {
                        _requestBodies.Add(body);
                    }
                }

                TaskCompletionSource? responseGateEntered;
                TaskCompletionSource? releaseResponses;
                lock (_sync)
                {
                    responseGateEntered = _responseGateEntered;
                    releaseResponses = _releaseResponses;
                }
                if (releaseResponses is not null)
                {
                    responseGateEntered!.TrySetResult();
                    await releaseResponses.Task.WaitAsync(_cts.Token).ConfigureAwait(false);
                }

                if (context.Request.HttpMethod.Equals("GET", StringComparison.OrdinalIgnoreCase)
                    && context.Request.Url?.AbsolutePath.EndsWith("/models", StringComparison.OrdinalIgnoreCase) == true)
                {
                    await WriteJsonAsync(context.Response, "{\"object\":\"list\",\"data\":[{\"id\":\"test-model\",\"object\":\"model\"}]}", _cts.Token).ConfigureAwait(false);
                    return;
                }

                if (context.Request.HttpMethod.Equals("POST", StringComparison.OrdinalIgnoreCase)
                    && context.Request.Url?.AbsolutePath.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase) == true)
                {
                    var unknownFinishTurn = ResolveUnknownFinishTurn(body);
                    if (RetryOutcome is { } outcome && body.Contains("OCA_RETRY_PROOF", StringComparison.Ordinal)
                        && !body.Contains("Generate a title", StringComparison.Ordinal))
                    {
                        var attempt = Interlocked.Increment(ref RetryRequests);
                        if (attempt == 1 && outcome is "success" or "exhausted")
                        {
                            context.Response.ContentType = "text/event-stream";
                            context.Response.SendChunked = true;
                            await using var writer = new StreamWriter(context.Response.OutputStream, new UTF8Encoding(false), leaveOpen: true);
                            await writer.WriteAsync("data: {\"id\":\"retry\",\"object\":\"chat.completion.chunk\",\"choices\":[{\"index\":0,\"delta\":{\"role\":\"assistant\",\"reasoning_content\":\"first thought\"}}]}\n\ndata: {\"id\":\"retry\",\"object\":\"chat.completion.chunk\",\"choices\":[{\"index\":0,\"delta\":{\"content\":\"partial attempt\"}}]}\n\n");
                            await writer.FlushAsync(_cts.Token);
                            await RetryPartialObserved.Task.WaitAsync(_cts.Token);
                            await writer.WriteAsync("data: {\"error\":{\"type\":\"server_error\",\"code\":\"server_error\",\"message\":\"service unavailable\"}}\n\n");
                            await writer.FlushAsync(_cts.Token);
                            context.Response.Close();
                        }
                        else if (outcome == "success")
                            await WriteSseTextCompletionAsync(context.Response, "recovered answer", "stop", _cts.Token);
                        else
                        {
                            context.Response.Headers["retry-after-ms"] = outcome == "interrupted" ? "60000" : "1";
                            await WriteJsonAsync(context.Response, outcome == "stopped" ? "{\"error\":{\"message\":\"invalid request\"}}" : "{\"error\":{\"message\":\"service unavailable\"}}", _cts.Token, outcome == "stopped" ? 400 : 503);
                        }
                        return;
                    }
                    if (CompactionTaskProof && !body.Contains("Generate a title", StringComparison.Ordinal))
                    {
                        if (body.Contains("OCA_COMPACTION_PARENT", StringComparison.Ordinal))
                        {
                            if (Interlocked.Increment(ref CompactionParentRequests) == 1)
                                await WriteSseToolCallAsync(context.Response, "compaction-task", "task",
                                    new Dictionary<string, object?> { ["description"] = "compacting child", ["prompt"] = "OCA_COMPACTION_CHILD", ["subagent_type"] = "general" }, _cts.Token);
                            else
                                await WriteSseTextCompletionAsync(context.Response, "parent received compacted result", "stop", _cts.Token);
                            return;
                        }
                        if (body.Contains("OCA_COMPACTION_CHILD", StringComparison.Ordinal))
                        {
                            if (Interlocked.Increment(ref CompactionChildRequests) == 1)
                                await WriteSseToolCallAsync(context.Response, "child-todo", "todowrite",
                                    new Dictionary<string, object?> { ["todos"] = Array.Empty<object>() }, _cts.Token, promptTokens: 95000);
                            else
                                await WriteSseTextCompletionAsync(context.Response, "exact artifact child summary", "stop", _cts.Token);
                            return;
                        }
                    }
                    if (unknownFinishTurn == 1)
                    {
                        UnknownFinishProviderScript script;
                        lock (_sync)
                        {
                            script = _unknownFinishScript!;
                        }

                        script.UnknownResponseStarted.TrySetResult();
                        await WriteSseTextCompletionAsync(
                            context.Response,
                            "intermediate unknown",
                            "unknown",
                            _cts.Token).ConfigureAwait(false);
                        return;
                    }

                    if (unknownFinishTurn == 2)
                    {
                        UnknownFinishProviderScript script;
                        lock (_sync)
                        {
                            script = _unknownFinishScript!;
                        }

                        await script.FinalRelease.Task.WaitAsync(_cts.Token).ConfigureAwait(false);
                        await WriteSseTextCompletionAsync(
                            context.Response,
                            "final after unknown",
                            "stop",
                            _cts.Token).ConfigureAwait(false);
                        return;
                    }

                    var readPermissionResponse = ResolveReadPermissionResponse(body);
                    if (readPermissionResponse is not null)
                    {
                        if (readPermissionResponse.ToolCalls is { Count: > 0 } toolCalls)
                        {
                            await WriteSseToolCallsAsync(context.Response, toolCalls, _cts.Token).ConfigureAwait(false);
                        }
                        else
                        {
                            await WriteSseChatCompletionAsync(context.Response, emitReasoning: false, _cts.Token).ConfigureAwait(false);
                        }
                        return;
                    }

                    var taskParityResponse = ResolveTaskParityResponse(body);
                    if (taskParityResponse is not null)
                    {
                        if (taskParityResponse.WaitForRelease is not null)
                        {
                            await taskParityResponse.WaitForRelease.WaitAsync(_cts.Token).ConfigureAwait(false);
                        }

                        if (taskParityResponse.ToolName is not null
                            && taskParityResponse.CallId is not null
                            && taskParityResponse.Arguments is not null)
                        {
                            await WriteSseToolCallAsync(
                                context.Response,
                                taskParityResponse.CallId,
                                taskParityResponse.ToolName,
                                taskParityResponse.Arguments,
                                _cts.Token).ConfigureAwait(false);
                        }
                        else
                        {
                            await WriteSseChatCompletionAsync(context.Response, emitReasoning: false, _cts.Token).ConfigureAwait(false);
                        }

                        return;
                    }

                    var delay = GetChatCompletionDelay(body);
                    if (delay > TimeSpan.Zero)
                    {
                        await Task.Delay(delay, _cts.Token).ConfigureAwait(false);
                    }

                    await WriteSseChatCompletionAsync(context.Response, ShouldEmitReasoning(body), _cts.Token).ConfigureAwait(false);
                    return;
                }

                context.Response.StatusCode = 404;
                context.Response.Close();
            }
            catch (OperationCanceledException) when (_cts.IsCancellationRequested)
            {
            }
            catch
            {
                try
                {
                    context.Response.StatusCode = 500;
                    context.Response.Close();
                }
                catch
                {
                }
            }
            finally
            {
                try
                {
                    context.Response.Close();
                }
                catch
                {
                }
            }
        }

        private TaskParityProviderResponse? ResolveTaskParityResponse(string body)
        {
            TaskParityProviderScript? script;
            lock (_sync)
            {
                script = _taskParityScript;
            }

            return script?.Resolve(body);
        }

        private ReadPermissionProviderResponse? ResolveReadPermissionResponse(string body)
        {
            ReadPermissionProviderScript? script;
            lock (_sync)
            {
                script = _readPermissionScript;
            }

            return script?.Resolve(body);
        }

        private int ResolveUnknownFinishTurn(string body)
        {
            UnknownFinishProviderScript? script;
            lock (_sync)
            {
                script = _unknownFinishScript;
            }

            return script?.Resolve(body) ?? 0;
        }

        private TimeSpan GetChatCompletionDelay(string body)
        {
            lock (_sync)
            {
                if (_delayedBodyNeedle is null
                    || !body.Contains(_delayedBodyNeedle, StringComparison.Ordinal))
                {
                    return TimeSpan.Zero;
                }

                return _delayedChatCompletionDuration;
            }
        }

        private bool ShouldEmitReasoning(string body)
        {
            lock (_sync)
            {
                return _reasoningBodyNeedle is not null && body.Contains(_reasoningBodyNeedle, StringComparison.Ordinal);
            }
        }

        private static async Task WriteJsonAsync(HttpListenerResponse response, string json, CancellationToken cancellationToken, int statusCode = 200)
        {
            var bytes = Encoding.UTF8.GetBytes(json);
            response.StatusCode = statusCode;
            response.ContentType = "application/json";
            response.ContentEncoding = Encoding.UTF8;
            response.ContentLength64 = bytes.Length;
            await response.OutputStream.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
            response.Close();
        }

        private static async Task WriteSseChatCompletionAsync(HttpListenerResponse response, bool emitReasoning, CancellationToken cancellationToken)
        {
            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var chunks = new List<string>
            {
                $"data: {{\"id\":\"chatcmpl-oca\",\"object\":\"chat.completion.chunk\",\"created\":{now},\"model\":\"test-model\",\"choices\":[{{\"index\":0,\"delta\":{{\"role\":\"assistant\"}},\"finish_reason\":null}}]}}",
            };
            if (emitReasoning)
            {
                chunks.Add($"data: {{\"id\":\"chatcmpl-oca\",\"object\":\"chat.completion.chunk\",\"created\":{now},\"model\":\"test-model\",\"choices\":[{{\"index\":0,\"delta\":{{\"reasoning_content\":\"artifact reasoning proof\"}},\"finish_reason\":null}}]}}");
            }

            chunks.Add($"data: {{\"id\":\"chatcmpl-oca\",\"object\":\"chat.completion.chunk\",\"created\":{now},\"model\":\"test-model\",\"choices\":[{{\"index\":0,\"delta\":{{\"content\":\"provider proof reply\"}},\"finish_reason\":null}}]}}");
            chunks.Add($"data: {{\"id\":\"chatcmpl-oca\",\"object\":\"chat.completion.chunk\",\"created\":{now},\"model\":\"test-model\",\"choices\":[{{\"index\":0,\"delta\":{{}},\"finish_reason\":\"stop\"}}],\"usage\":{{\"prompt_tokens\":1,\"completion_tokens\":1,\"total_tokens\":2}}}}");
            chunks.Add("data: [DONE]");
            chunks.Add(string.Empty);
            var bytes = Encoding.UTF8.GetBytes(string.Join("\n\n", chunks));
            response.StatusCode = 200;
            response.ContentType = "text/event-stream";
            response.ContentEncoding = Encoding.UTF8;
            response.ContentLength64 = bytes.Length;
            await response.OutputStream.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
            response.Close();
        }

        private static async Task WriteSseTextCompletionAsync(
            HttpListenerResponse response,
            string text,
            string finishReason,
            CancellationToken cancellationToken)
        {
            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var bytes = Encoding.UTF8.GetBytes(string.Join("\n\n",
            [
                $"data: {{\"id\":\"chatcmpl-oca-unknown\",\"object\":\"chat.completion.chunk\",\"created\":{now},\"model\":\"test-model\",\"choices\":[{{\"index\":0,\"delta\":{{\"role\":\"assistant\"}},\"finish_reason\":null}}]}}",
                $"data: {{\"id\":\"chatcmpl-oca-unknown\",\"object\":\"chat.completion.chunk\",\"created\":{now},\"model\":\"test-model\",\"choices\":[{{\"index\":0,\"delta\":{{\"content\":{JsonSerializer.Serialize(text)}}},\"finish_reason\":null}}]}}",
                $"data: {{\"id\":\"chatcmpl-oca-unknown\",\"object\":\"chat.completion.chunk\",\"created\":{now},\"model\":\"test-model\",\"choices\":[{{\"index\":0,\"delta\":{{}},\"finish_reason\":{JsonSerializer.Serialize(finishReason)}}}],\"usage\":{{\"prompt_tokens\":1,\"completion_tokens\":1,\"total_tokens\":2}}}}",
                "data: [DONE]",
                string.Empty,
            ]));
            response.StatusCode = 200;
            response.ContentType = "text/event-stream";
            response.ContentEncoding = Encoding.UTF8;
            response.ContentLength64 = bytes.Length;
            await response.OutputStream.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
            response.Close();
        }

        private static async Task WriteSseToolCallAsync(
            HttpListenerResponse response,
            string callId,
            string toolName,
            IReadOnlyDictionary<string, object?> arguments,
            CancellationToken cancellationToken,
            int promptTokens = 1)
        {
            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var roleChunk = JsonSerializer.Serialize(new
            {
                id = "chatcmpl-oca-tool",
                @object = "chat.completion.chunk",
                created = now,
                model = "test-model",
                choices = new[] { new { index = 0, delta = (object)new { role = "assistant" }, finish_reason = (string?)null } },
            });
            var toolChunk = JsonSerializer.Serialize(new
            {
                id = "chatcmpl-oca-tool",
                @object = "chat.completion.chunk",
                created = now,
                model = "test-model",
                choices = new[]
                {
                    new
                    {
                        index = 0,
                        delta = (object)new
                        {
                            tool_calls = new[]
                            {
                                new
                                {
                                    index = 0,
                                    id = callId,
                                    type = "function",
                                    function = new { name = toolName, arguments = JsonSerializer.Serialize(arguments) },
                                },
                            },
                        },
                        finish_reason = (string?)null,
                    },
                },
            });
            var finishChunk = JsonSerializer.Serialize(new
            {
                id = "chatcmpl-oca-tool",
                @object = "chat.completion.chunk",
                created = now,
                model = "test-model",
                choices = new[] { new { index = 0, delta = (object)new { }, finish_reason = "tool_calls" } },
                usage = new { prompt_tokens = promptTokens, completion_tokens = 1, total_tokens = promptTokens + 1 },
            });
            var chunks = new[]
            {
                $"data: {roleChunk}",
                $"data: {toolChunk}",
                $"data: {finishChunk}",
                "data: [DONE]",
                string.Empty,
            };
            var bytes = Encoding.UTF8.GetBytes(string.Join("\n\n", chunks));
            response.StatusCode = 200;
            response.ContentType = "text/event-stream";
            response.ContentEncoding = Encoding.UTF8;
            response.ContentLength64 = bytes.Length;
            await response.OutputStream.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
            response.Close();
        }

        private static async Task WriteSseToolCallsAsync(
            HttpListenerResponse response,
            IReadOnlyList<ProviderToolCall> calls,
            CancellationToken cancellationToken)
        {
            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var roleChunk = JsonSerializer.Serialize(new
            {
                id = "chatcmpl-oca-tools",
                @object = "chat.completion.chunk",
                created = now,
                model = "test-model",
                choices = new[] { new { index = 0, delta = (object)new { role = "assistant" }, finish_reason = (string?)null } },
            });
            var toolChunk = JsonSerializer.Serialize(new
            {
                id = "chatcmpl-oca-tools",
                @object = "chat.completion.chunk",
                created = now,
                model = "test-model",
                choices = new[]
                {
                    new
                    {
                        index = 0,
                        delta = (object)new
                        {
                            tool_calls = calls.Select((call, index) => new
                            {
                                index,
                                id = call.CallId,
                                type = "function",
                                function = new { name = call.ToolName, arguments = JsonSerializer.Serialize(call.Arguments) },
                            }).ToArray(),
                        },
                        finish_reason = (string?)null,
                    },
                },
            });
            var finishChunk = JsonSerializer.Serialize(new
            {
                id = "chatcmpl-oca-tools",
                @object = "chat.completion.chunk",
                created = now,
                model = "test-model",
                choices = new[] { new { index = 0, delta = (object)new { }, finish_reason = "tool_calls" } },
                usage = new { prompt_tokens = 1, completion_tokens = 1, total_tokens = 2 },
            });
            var bytes = Encoding.UTF8.GetBytes(string.Join("\n\n",
            [
                $"data: {roleChunk}",
                $"data: {toolChunk}",
                $"data: {finishChunk}",
                "data: [DONE]",
                string.Empty,
            ]));
            response.StatusCode = 200;
            response.ContentType = "text/event-stream";
            response.ContentEncoding = Encoding.UTF8;
            response.ContentLength64 = bytes.Length;
            await response.OutputStream.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
            response.Close();
        }

        private static int GetFreeTcpPort()
        {
            var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            return port;
        }
    }

    private sealed class UnknownFinishProviderScript(string prompt)
    {
        private int _requestCount;

        public TaskCompletionSource SecondRequestEntered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource UnknownResponseStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource FinalRelease { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public int RequestCount => Volatile.Read(ref _requestCount);

        public int Resolve(string body)
        {
            if (!body.Contains(prompt, StringComparison.Ordinal))
            {
                return 0;
            }

            var request = Interlocked.Increment(ref _requestCount);
            if (request == 2)
            {
                SecondRequestEntered.TrySetResult();
            }

            if (request > 2)
            {
                throw new InvalidOperationException("Unknown-finish proof received more than two provider requests.");
            }

            return request;
        }
    }

    private sealed class TaskParityProviderScript(
        string freshParentPrompt,
        string freshChildPrompt,
        string resumeParentPrompt,
        string resumeChildPrompt)
    {
        private readonly object _sync = new();
        private readonly TaskCompletionSource _freshChildToolFollowUpEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _releaseFreshChildToolFollowUp = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _resumeChildToolFollowUpEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _releaseResumeChildToolFollowUp = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _freshParentRequests;
        private int _freshChildRequests;
        private int _resumeParentRequests;
        private int _resumeChildRequests;
        private string? _resumeTaskId;

        public async Task WaitForFreshChildToolFollowUpAsync(TimeSpan timeout)
        {
            await _freshChildToolFollowUpEntered.Task.WaitAsync(timeout).ConfigureAwait(false);
        }

        public void ReleaseFreshChildToolFollowUp()
        {
            _releaseFreshChildToolFollowUp.TrySetResult();
        }

        public async Task WaitForResumeChildToolFollowUpAsync(TimeSpan timeout)
        {
            await _resumeChildToolFollowUpEntered.Task.WaitAsync(timeout).ConfigureAwait(false);
        }

        public void ReleaseResumeChildToolFollowUp()
        {
            _releaseResumeChildToolFollowUp.TrySetResult();
        }

        public void SetResumeTaskId(string taskId)
        {
            lock (_sync)
            {
                _resumeTaskId = taskId;
            }
        }

        public TaskParityProviderResponse? Resolve(string body)
        {
            lock (_sync)
            {
                if (body.Contains(resumeParentPrompt, StringComparison.Ordinal))
                {
                    _resumeParentRequests++;
                    if (_resumeParentRequests == 1)
                    {
                        if (string.IsNullOrWhiteSpace(_resumeTaskId))
                        {
                            throw new InvalidOperationException("Resume task id was not configured before the provider request.");
                        }

                        return ToolCall(
                            "call_oca_task_resume",
                            "task",
                            new Dictionary<string, object?>
                            {
                                ["description"] = "Resume artifact proof",
                                ["prompt"] = resumeChildPrompt,
                                ["subagent_type"] = "general",
                                ["task_id"] = _resumeTaskId,
                            });
                    }

                    return Text();
                }

                if (body.Contains(freshParentPrompt, StringComparison.Ordinal))
                {
                    _freshParentRequests++;
                    return _freshParentRequests == 1
                        ? ToolCall(
                            "call_oca_task_fresh",
                            "task",
                            new Dictionary<string, object?>
                            {
                                ["description"] = "Inspect artifact proof",
                                ["prompt"] = freshChildPrompt,
                                ["subagent_type"] = "general",
                            })
                        : Text();
                }

                if (body.Contains(resumeChildPrompt, StringComparison.Ordinal))
                {
                    _resumeChildRequests++;
                    if (_resumeChildRequests == 1)
                    {
                        return ToolCall(
                            "call_oca_glob_resume",
                            "glob",
                            new Dictionary<string, object?> { ["pattern"] = "*.md" });
                    }

                    if (_resumeChildRequests == 2)
                    {
                        _resumeChildToolFollowUpEntered.TrySetResult();
                        return Text(_releaseResumeChildToolFollowUp.Task);
                    }

                    return Text();
                }

                if (body.Contains(freshChildPrompt, StringComparison.Ordinal))
                {
                    _freshChildRequests++;
                    if (_freshChildRequests == 1)
                    {
                        return ToolCall(
                            "call_oca_glob_fresh",
                            "glob",
                            new Dictionary<string, object?> { ["pattern"] = "*.cs" });
                    }

                    if (_freshChildRequests == 2)
                    {
                        _freshChildToolFollowUpEntered.TrySetResult();
                        return Text(_releaseFreshChildToolFollowUp.Task);
                    }

                    return Text();
                }

                return null;
            }
        }

        private static TaskParityProviderResponse ToolCall(
            string callId,
            string toolName,
            IReadOnlyDictionary<string, object?> arguments)
        {
            return new TaskParityProviderResponse(callId, toolName, arguments, WaitForRelease: null);
        }

        private static TaskParityProviderResponse Text(Task? waitForRelease = null)
        {
            return new TaskParityProviderResponse(CallId: null, ToolName: null, Arguments: null, waitForRelease);
        }
    }

    private sealed record TaskParityProviderResponse(
        string? CallId,
        string? ToolName,
        IReadOnlyDictionary<string, object?>? Arguments,
        Task? WaitForRelease);

    private sealed class ReadPermissionProviderScript(
        string stopPrompt,
        string advancePrompt,
        IReadOnlyList<string> stopPaths,
        IReadOnlyList<string> advancePaths)
    {
        private readonly object _sync = new();
        private int _stopRequests;
        private int _advanceRequests;

        public ReadPermissionProviderResponse? Resolve(string body)
        {
            lock (_sync)
            {
                if (!OffersReadTool(body))
                {
                    return null;
                }

                if (body.Contains(advancePrompt, StringComparison.Ordinal))
                {
                    _advanceRequests++;
                    return _advanceRequests == 1
                        ? Tools(advancePaths.Select((path, index) => Call($"call_oca_read_advance_{index + 1}", path)).ToArray())
                        : Text();
                }

                if (body.Contains(stopPrompt, StringComparison.Ordinal))
                {
                    _stopRequests++;
                    return _stopRequests == 1
                        ? Tools(stopPaths.Select((path, index) => Call($"call_oca_read_stop_{index + 1}", path)).ToArray())
                        : Text();
                }

                return null;
            }
        }

        private static bool OffersReadTool(string body)
        {
            using var document = JsonDocument.Parse(body);
            return document.RootElement.TryGetProperty("tools", out var tools)
                   && tools.ValueKind == JsonValueKind.Array
                   && tools.EnumerateArray().Any(tool =>
                       tool.TryGetProperty("function", out var function)
                       && function.ValueKind == JsonValueKind.Object
                       && function.TryGetProperty("name", out var name)
                       && string.Equals(name.GetString(), "read", StringComparison.Ordinal));
        }

        private static ProviderToolCall Call(string id, string path) =>
            new(id, "read", new Dictionary<string, object?> { ["filePath"] = path });

        private static ReadPermissionProviderResponse Tools(IReadOnlyList<ProviderToolCall> calls) => new(calls);

        private static ReadPermissionProviderResponse Text() => new(null);
    }

    private sealed record ProviderToolCall(
        string CallId,
        string ToolName,
        IReadOnlyDictionary<string, object?> Arguments);

    private sealed record ReadPermissionProviderResponse(IReadOnlyList<ProviderToolCall>? ToolCalls);
}
