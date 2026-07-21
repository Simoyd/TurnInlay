using System.Buffers;
using System.Collections.Concurrent;
using System.ComponentModel;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using OpenCodeAvalonia.Core;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class OpenCodeRuntimeSessionTests
{
    [Fact]
    public async Task ConcurrentDisposeWaitsForTheSingleOwnedDisposal()
    {
        using var server = new FakeOpenCodeServer();
        var session = await server.CreateSessionAsync();
        var stateLock = Assert.IsType<SemaphoreSlim>(typeof(OpenCodeRuntimeSession)
            .GetField("_stateLock", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(session));
        await stateLock.WaitAsync();

        var firstDispose = session.DisposeAsync().AsTask();
        var secondDispose = session.DisposeAsync().AsTask();
        try
        {
            await Task.Delay(100);
            Assert.False(firstDispose.IsCompleted);
            Assert.False(secondDispose.IsCompleted);
        }
        finally
        {
            stateLock.Release();
        }

        await Task.WhenAll(firstDispose, secondDispose).WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Equal(OpenCodeSessionState.Disposed, session.State);
    }

    [Fact]
    public async Task TerminalLatchDoesNotDeadlockSnapshotImportWaitingForEventApplication()
    {
        using var exportServer = new FakeOpenCodeServer();
        await using var exportSession = await exportServer.CreateSessionAsync(
            existingSessionId: exportServer.SessionId,
            createSessionOnStart: false);
        var snapshot = await ((IOpenCodeSnapshotSession)exportSession).ExportSnapshotAsync();

        using var importServer = new FakeOpenCodeServer();
        importServer.SetMessages(snapshot.SessionId, []);
        importServer.SetStatus(snapshot.SessionId, new { type = "idle" });
        importServer.SetTurnsPayload(snapshot.SessionId, new { turns = Array.Empty<object>() });
        await using var importSession = await importServer.CreateSessionAsync(createSessionOnStart: false);
        var eventApplicationLock = Assert.IsType<SemaphoreSlim>(typeof(OpenCodeRuntimeSession)
            .GetField("_eventApplicationLock", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(importSession));
        var sessionMutationLock = Assert.IsType<SemaphoreSlim>(typeof(OpenCodeRuntimeSession)
            .GetField("_sessionMutationLock", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(importSession));
        var latchTerminal = typeof(OpenCodeRuntimeSession).GetMethod(
            "TryLatchTerminalBoundaryFailureAsync",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        var terminalExpectation = Activator.CreateInstance(latchTerminal.GetParameters()[4].ParameterType);

        await eventApplicationLock.WaitAsync();
        var import = ((IOpenCodeSnapshotSession)importSession).ImportSnapshotAsync(snapshot);
        try
        {
            await Task.Delay(100);
            Assert.False(import.IsCompleted);
            Assert.Equal(1, sessionMutationLock.CurrentCount);

            var terminal = Assert.IsAssignableFrom<Task<bool>>(latchTerminal.Invoke(
                importSession,
                [null, "terminal while import is queued", false, false, terminalExpectation, false]));
            Assert.True(await terminal.WaitAsync(TimeSpan.FromSeconds(3)));
        }
        finally
        {
            eventApplicationLock.Release();
        }

        await Assert.ThrowsAnyAsync<Exception>(() => import.WaitAsync(TimeSpan.FromSeconds(3)));
        Assert.Equal(OpenCodeSessionState.Faulted, importSession.State);
    }

    [Fact]
    public async Task DeferredTerminalIntentRejectsQueuedMutationBeforeLatchAcquiresMutationLock()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var runtimeType = typeof(OpenCodeRuntimeSession);
        var mutationLock = Assert.IsType<SemaphoreSlim>(runtimeType
            .GetField("_sessionMutationLock", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(session));
        var refreshGeneration = Assert.IsType<long>(runtimeType
            .GetField("_refreshGeneration", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(session));
        var queueTerminal = runtimeType.GetMethod(
            "QueueTerminalBoundaryFailure",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        var cleanupFailedInitialization = runtimeType.GetMethod(
            "CleanupFailedInitializationResourcesAsync",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        var eventGenerationField = runtimeType.GetField("_eventLoopGeneration", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var eventGeneration = Assert.IsType<long>(eventGenerationField.GetValue(session));
        var expectationType = queueTerminal.GetParameters()[2].ParameterType;
        var expectation = Activator.CreateInstance(expectationType, [eventGeneration, null, refreshGeneration]);

        await mutationLock.WaitAsync();
        try
        {
            queueTerminal.Invoke(session, [session.SessionId, "deferred baseline failed", expectation]);
            await Assert.IsAssignableFrom<Task>(cleanupFailedInitialization.Invoke(session, null));
            Assert.Equal(eventGeneration, Assert.IsType<long>(eventGenerationField.GetValue(session)));
            var rejectedMutation = session.SetAgentAsync("blocked-by-terminal-intent");
            await Assert.ThrowsAsync<InvalidOperationException>(() => rejectedMutation);
            Assert.NotEqual("blocked-by-terminal-intent", session.Capabilities.CurrentAgent);
        }
        finally
        {
            mutationLock.Release();
        }

        await WaitUntilAsync(() => session.State == OpenCodeSessionState.Faulted, TimeSpan.FromSeconds(3));
    }

    [Theory]
    [InlineData("_eventLoopGeneration", 0)]
    [InlineData("_catalogGlobalEventGeneration", 1)]
    [InlineData("_refreshGeneration", 2)]
    public async Task RetiredTerminalGenerationDoesNotPoisonReplacementMutationAdmission(
        string generationFieldName,
        int expectationIndex)
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var runtimeType = typeof(OpenCodeRuntimeSession);
        var mutationLock = Assert.IsType<SemaphoreSlim>(runtimeType
            .GetField("_sessionMutationLock", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(session));
        var generationField = runtimeType.GetField(generationFieldName, BindingFlags.Instance | BindingFlags.NonPublic)!;
        var generation = Assert.IsType<long>(generationField.GetValue(session));
        var intentCountField = runtimeType.GetField("_terminalBoundaryIntentCount", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var latchTerminal = runtimeType.GetMethod(
            "TryLatchTerminalBoundaryFailureAsync",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        var expectationValues = new object?[] { null, null, null };
        expectationValues[expectationIndex] = generation;
        var expectation = Activator.CreateInstance(latchTerminal.GetParameters()[4].ParameterType, expectationValues);

        await mutationLock.WaitAsync();
        Task<bool> terminal;
        try
        {
            terminal = Assert.IsAssignableFrom<Task<bool>>(latchTerminal.Invoke(
                session,
                [session.SessionId, "retired event generation", false, false, expectation, false]));
            await WaitUntilAsync(
                () => Assert.IsType<int>(intentCountField.GetValue(session)) == 1,
                TimeSpan.FromSeconds(3));
            generationField.SetValue(session, generation + 1);
        }
        finally
        {
            mutationLock.Release();
        }

        Assert.False(await terminal.WaitAsync(TimeSpan.FromSeconds(3)));
        var admission = Assert.IsType<CancellationTokenSource>(runtimeType
            .GetField("_mutationAdmissionCts", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(session));
        Assert.False(admission.IsCancellationRequested);
        await session.SetAgentAsync("replacement-remains-usable");
        Assert.Equal("replacement-remains-usable", session.Capabilities.CurrentAgent);
        Assert.NotEqual(OpenCodeSessionState.Faulted, session.State);
    }

    [Fact]
    public async Task DisposalCancelsInFlightPromptWithoutTerminalRecovery()
    {
        using var server = new FakeOpenCodeServer();
        var session = await server.CreateSessionAsync();
        var gate = server.DelayNextPromptAsyncRequest();
        var submit = session.SubmitAsync("dispose while prompt is in flight");
        await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));

        var dispose = session.DisposeAsync().AsTask();
        try
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => submit.WaitAsync(TimeSpan.FromSeconds(3)));
            await dispose.WaitAsync(TimeSpan.FromSeconds(3));
        }
        finally
        {
            gate.Release();
            await session.DisposeAsync();
        }

        Assert.Null(session.LastError);
        Assert.DoesNotContain(session.Messages, IsRuntimeTerminalPromptMessage);
        Assert.Equal(OpenCodeSessionState.Disposed, session.State);
    }

    [Fact]
    public async Task DisposalCancelsSnapshotImportWithoutTerminalizingSession()
    {
        using var importServer = new FakeOpenCodeServer();
        using var exportServer = new FakeOpenCodeServer();
        exportServer.QueueNextSessionId(importServer.SessionId);
        await using var exportSession = await exportServer.CreateSessionAsync();
        var snapshot = await ((IOpenCodeSnapshotSession)exportSession).ExportSnapshotAsync();

        importServer.SetMessages(snapshot.SessionId, []);
        importServer.SetStatus(snapshot.SessionId, new { type = "idle" });
        importServer.SetTurnsPayload(snapshot.SessionId, new { turns = Array.Empty<object>() });
        var importSession = await importServer.CreateSessionAsync(createSessionOnStart: false);
        var gate = importServer.DelayNextSessionInfoRequest();
        var import = ((IOpenCodeSnapshotSession)importSession).ImportSnapshotAsync(snapshot);
        await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));

        var dispose = importSession.DisposeAsync().AsTask();
        try
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => import.WaitAsync(TimeSpan.FromSeconds(3)));
            await dispose.WaitAsync(TimeSpan.FromSeconds(3));
        }
        finally
        {
            gate.Release();
            await importSession.DisposeAsync();
        }

        var runtimeType = typeof(OpenCodeRuntimeSession);
        Assert.Null(importSession.LastError);
        Assert.Null(runtimeType.GetField("_terminalRuntimeFailure", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(importSession));
        Assert.Equal(0, Assert.IsType<long>(runtimeType.GetField("_terminalGeneration", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(importSession)));
        Assert.Equal(OpenCodeSessionState.Disposed, importSession.State);
    }

    [Theory]
    [MemberData(nameof(ManagedWslDistroNameTestCases.All), MemberType = typeof(ManagedWslDistroNameTestCases))]
    public void RuntimeSessionAppliesExactManagedWslDistroGrammarBeforeStartup(string distro, bool expected)
    {
        var configuration = new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = Path.GetTempPath(),
            AcquisitionKind = OpenCodeRuntimeAcquisitionKind.ManagedWsl,
            ExecutionTarget = new OpenCodeRuntimeExecutionTarget(OpenCodeRuntimeTargetKind.WslDistro, distro, "/home/test/workspace"),
        };

        if (expected)
        {
            var session = new OpenCodeRuntimeSession(configuration);
            Assert.Equal(distro, session.ExecutionTarget.Authority);
            return;
        }

        Assert.Throws<ArgumentException>(() => new OpenCodeRuntimeSession(configuration));
    }

    [Fact]
    public void RuntimeSessionConstructorsAreAdvancedWhileStartFactoryRemainsMainline()
    {
        RuntimeApiGuardAssertions.AssertEditorBrowsable(typeof(OpenCodeRuntimeSession), EditorBrowsableState.Advanced);

        var constructors = typeof(OpenCodeRuntimeSession).GetConstructors(BindingFlags.Instance | BindingFlags.Public);
        Assert.NotEmpty(constructors);
        foreach (var constructor in constructors)
        {
            RuntimeApiGuardAssertions.AssertEditorBrowsable(constructor, EditorBrowsableState.Advanced);
        }

        Assert.Null(typeof(OpenCodeRuntime).GetCustomAttribute<EditorBrowsableAttribute>());
        Assert.Null(typeof(OpenCodeRuntime)
            .GetMethod(nameof(OpenCodeRuntime.StartSessionAsync), [typeof(OpenCodeRuntimeConfiguration), typeof(string), typeof(OpenCodePersistenceOptions), typeof(CancellationToken)])!
            .GetCustomAttribute<EditorBrowsableAttribute>());
        Assert.Null(typeof(OpenCodeRuntimeSessionRunner).GetCustomAttribute<EditorBrowsableAttribute>());
        Assert.Null(typeof(OpenCodeRuntime)
            .GetMethod(nameof(OpenCodeRuntime.StartSessionRunnerAsync), [typeof(OpenCodeRuntimeConfiguration), typeof(string), typeof(OpenCodePersistenceOptions), typeof(CancellationToken)])!
            .GetCustomAttribute<EditorBrowsableAttribute>());
    }

    [Fact]
    public async Task NoActiveSessionCatalogBootstrapLoadsCapabilitiesWithoutSessionCreateAttachOrAutosaveRestore()
    {
        using var server = new FakeOpenCodeServer();
        server.SetProviderPayload(CreateOpenAiRunTargetProviderPayload());
        var workspace = Directory.CreateTempSubdirectory("oca-runtime-workspace-");
        var storageRoot = Directory.CreateTempSubdirectory("oca-runtime-storage-");
        try
        {
            await using var session = await server.CreateSessionAsync(
                workspace.FullName,
                storageRoot.FullName,
                new OpenCodePersistenceOptions { Enabled = true, AutosaveEnabled = true },
                preferredModel: null,
                existingSessionId: null,
                createSessionOnStart: false,
                restoreLatestAutosaveOnStart: false);

            Assert.Equal(OpenCodeSessionState.Ready, session.State);
            Assert.Empty(session.SessionId);
            Assert.NotEmpty(session.Capabilities.AvailableModels);
            Assert.NotNull(session.Capabilities.CurrentModel);
            Assert.Empty(session.Messages);
            Assert.Equal(0, server.CreateSessionRequestCount);
            Assert.Equal(0, server.CountRequests("/session"));
            Assert.Equal(0, server.CountRequests($"/session/{server.SessionId}"));
            Assert.DoesNotContain(server.RequestPaths, path => path.StartsWith("/session/", StringComparison.Ordinal));
        }
        finally
        {
            workspace.Delete(recursive: true);
            storageRoot.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task MessageEventsUsePropertiesSessionIdForRefresh()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();

        await Task.Delay(300);
        Assert.Empty(session.Messages);

        server.SetMessages(session.SessionId, [server.CreateAssistantMessage("msg_1", "READY")]);

        server.PushEvent("message.updated", new
        {
            sessionID = "ses_other",
            info = new
            {
                id = "msg_other",
                sessionID = "ses_other",
            },
        });

        await Task.Delay(300);
        Assert.Empty(session.Messages);

        server.PushEvent("message.updated", new
        {
            sessionID = session.SessionId,
            info = new
            {
                id = "msg_1",
                sessionID = session.SessionId,
            },
        });

        await WaitUntilAsync(
            () => session.Messages.Any(message =>
                message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "READY")),
            TimeSpan.FromSeconds(3));
    }

    [Fact]
    public async Task MessageEventsAcceptPropertiesSessionIdCamelCaseForDirectSse()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-user", "stream"),
            server.CreateAssistantMessage("msg-stream", string.Empty, "msg-user"),
        ]);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => session.Messages.Any(message => message.Id == "msg-stream"), TimeSpan.FromSeconds(3));

        server.PushEvent("message.part.delta", new
        {
            sessionId = session.SessionId,
            messageID = "msg-stream",
            partID = "0",
            field = "text",
            delta = "lowercase session id event",
        });

        await WaitUntilAsync(
            () => session.Messages.Any(message => message.Id == "msg-stream"
                && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "lowercase session id event")),
            TimeSpan.FromSeconds(3));
    }

    [Fact]
    public async Task ReasoningRouteParsingAcceptsOnlySafeNestedUnixMilliseconds()
    {
        using var server = new FakeOpenCodeServer();
        const long startedAt = 1_750_000_000_000;
        const long completedAt = startedAt + 13_700;
        server.SetMessages(server.SessionId,
        [
            new
            {
                info = new
                {
                    id = "msg-reasoning-times",
                    role = "assistant",
                    time = new { created = startedAt, start = 99L, end = 100L },
                },
                parts = new object[]
                {
                    new { id = "valid", type = "reasoning", text = "valid", time = new { start = (object)startedAt, end = (object)completedAt } },
                    new { id = "active", type = "reasoning", text = "active", time = new { start = (object)startedAt, end = (object?)null } },
                    new { id = "negative", type = "reasoning", text = "negative", time = new { start = (object)(-1L), end = (object)(-1L) } },
                    new { id = "fractional", type = "reasoning", text = "fractional", time = new { start = (object)1.5, end = (object)2.5 } },
                    new { id = "string", type = "reasoning", text = "string", time = new { start = (object)startedAt.ToString(CultureInfo.InvariantCulture), end = (object)completedAt.ToString(CultureInfo.InvariantCulture) } },
                    new { id = "range", type = "reasoning", text = "range", time = new { start = (object)long.MaxValue, end = (object)long.MaxValue } },
                    new { id = "missing", type = "reasoning", text = "missing" },
                    new { id = "end-only", type = "reasoning", text = "end-only", time = new { end = (object)completedAt } },
                    new { id = "invalid-end", type = "reasoning", text = "invalid-end", time = new { start = (object)startedAt, end = (object)"invalid" } },
                    new { id = "inverted", type = "reasoning", text = "inverted", time = new { start = (object)completedAt, end = (object)startedAt } },
                },
            },
        ]);

        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => session.Messages.Any(message => message.Id == "msg-reasoning-times"), TimeSpan.FromSeconds(3));

        var parts = session.Messages.Single(message => message.Id == "msg-reasoning-times").Parts
            .OfType<OpenCodeReasoningMessagePart>()
            .ToArray();
        Assert.Equal(10, parts.Length);
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(startedAt), parts[0].StartedAt);
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(completedAt), parts[0].CompletedAt);
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(startedAt), parts[1].StartedAt);
        Assert.Null(parts[1].CompletedAt);
        Assert.All(parts.Skip(2).Take(6), part =>
        {
            Assert.Null(part.StartedAt);
            Assert.Null(part.CompletedAt);
        });
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(startedAt), parts[8].StartedAt);
        Assert.Null(parts[8].CompletedAt);
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(completedAt), parts[9].StartedAt);
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(startedAt), parts[9].CompletedAt);
    }

    [Fact]
    public async Task ReasoningSseAndStaleRefreshPreserveLongestTextAndRicherTiming()
    {
        using var server = new FakeOpenCodeServer();
        const long startedAt = 1_750_000_000_000;
        const long completedAt = startedAt + 3_100;
        server.SetMessages(server.SessionId,
        [
            server.CreateReasoningMessage("msg-reasoning-live", "short", "msg-user", startedAt: startedAt),
        ]);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => session.Messages.Any(message => message.Id == "msg-reasoning-live"), TimeSpan.FromSeconds(3));

        server.PushEvent("message.part.updated", new
        {
            sessionID = session.SessionId,
            time = completedAt,
            part = new
            {
                id = "0",
                messageID = "msg-reasoning-live",
                type = "reasoning",
                text = "longer live reasoning",
                time = new { start = startedAt },
            },
        });
        await WaitUntilAsync(
            () => session.Messages.Single(message => message.Id == "msg-reasoning-live").Parts
                .OfType<OpenCodeReasoningMessagePart>()
                .Single().Text == "longer live reasoning",
            TimeSpan.FromSeconds(3));

        var active = session.Messages.Single(message => message.Id == "msg-reasoning-live").Parts
            .OfType<OpenCodeReasoningMessagePart>()
            .Single();
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(startedAt), active.StartedAt);
        Assert.Null(active.CompletedAt);

        server.SetMessages(server.SessionId,
        [
            server.CreateReasoningMessage("msg-reasoning-live", "short route", "msg-user", startedAt: startedAt, completedAt: completedAt),
        ]);
        await InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.Transcript, CancellationToken.None);

        var completed = session.Messages.Single(message => message.Id == "msg-reasoning-live").Parts
            .OfType<OpenCodeReasoningMessagePart>()
            .Single();
        Assert.Equal("longer live reasoning", completed.Text);
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(startedAt), completed.StartedAt);
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(completedAt), completed.CompletedAt);

        server.SetMessages(server.SessionId,
        [
            server.CreateReasoningMessage("msg-reasoning-live", "stale route", "msg-user"),
        ]);
        await InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.Transcript, CancellationToken.None);

        var afterStaleRefresh = session.Messages.Single(message => message.Id == "msg-reasoning-live").Parts
            .OfType<OpenCodeReasoningMessagePart>()
            .Single();
        Assert.Equal("longer live reasoning", afterStaleRefresh.Text);
        Assert.Equal(completed.StartedAt, afterStaleRefresh.StartedAt);
        Assert.Equal(completed.CompletedAt, afterStaleRefresh.CompletedAt);

        server.SetMessages(server.SessionId,
        [
            new
            {
                info = new
                {
                    id = "msg-reasoning-live",
                    role = "assistant",
                    parentID = "msg-user",
                    time = new { created = startedAt },
                },
                parts = Array.Empty<object>(),
            },
        ]);
        await InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.Transcript, CancellationToken.None);

        var afterMissingPartRefresh = session.Messages.Single(message => message.Id == "msg-reasoning-live").Parts
            .OfType<OpenCodeReasoningMessagePart>()
            .Single();
        Assert.Equal("longer live reasoning", afterMissingPartRefresh.Text);
        Assert.Equal(completed.StartedAt, afterMissingPartRefresh.StartedAt);
        Assert.Equal(completed.CompletedAt, afterMissingPartRefresh.CompletedAt);
    }

    [Fact]
    public async Task ReasoningPendingCompletionSurvivesCaughtUpStaleRefreshTimingConflicts()
    {
        using var server = new FakeOpenCodeServer();
        const long startedAt = 1_750_000_000_000;
        const long completedAt = startedAt + 3_100;
        server.SetMessages(server.SessionId,
        [
            server.CreateReasoningMessage("msg-reasoning-pending", "reason", "msg-user", startedAt: startedAt),
        ]);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => session.Messages.Any(message => message.Id == "msg-reasoning-pending"), TimeSpan.FromSeconds(3));

        server.PushEvent("message.part.delta", new
        {
            sessionID = session.SessionId,
            messageID = "msg-reasoning-pending",
            partID = "0",
            field = "text",
            delta = "ing",
        });
        await WaitUntilAsync(
            () => session.Messages.Single(message => message.Id == "msg-reasoning-pending").Parts
                .OfType<OpenCodeReasoningMessagePart>().Single().Text == "reasoning",
            TimeSpan.FromSeconds(3));

        server.PushEvent("message.part.updated", new
        {
            sessionID = session.SessionId,
            part = new
            {
                id = "0",
                messageID = "msg-reasoning-pending",
                type = "reasoning",
                text = "reasoning",
                time = new { start = startedAt, end = completedAt },
            },
        });
        await WaitUntilAsync(
            () => session.Messages.Single(message => message.Id == "msg-reasoning-pending").Parts
                .OfType<OpenCodeReasoningMessagePart>().Single().CompletedAt is not null,
            TimeSpan.FromSeconds(3));

        server.PushEventWithoutTranscriptProjection("message.part.delta", new
        {
            sessionID = session.SessionId,
            messageID = "msg-reasoning-pending",
            partID = "0",
            field = "text",
            delta = " duplicate",
        });
        await WaitUntilAsync(
            () => session.ExportDiagnosticSnapshot().Events.Any(entry =>
                entry.Kind == "stream-delta"
                && entry.Action == "rejected"
                && entry.DeltaRejectReason == "completed-part"),
            TimeSpan.FromSeconds(3));
        Assert.Equal(
            "reasoning",
            session.Messages.Single(message => message.Id == "msg-reasoning-pending").Parts
                .OfType<OpenCodeReasoningMessagePart>().Single().Text);

        server.SetMessages(server.SessionId,
        [
            server.CreateReasoningMessage("msg-reasoning-pending", "reasoning", "msg-user", startedAt: startedAt, completedAt: completedAt),
        ]);
        await InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.Transcript, CancellationToken.None);
        Assert.Equal(0, GetPendingLivePartCount(session));

        server.SetMessages(server.SessionId,
        [
            server.CreateReasoningMessage("msg-reasoning-pending", "reasoning", "msg-user", startedAt: startedAt + 50_000, completedAt: completedAt + 50_000),
        ]);
        await InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.Transcript, CancellationToken.None);
        var afterConflict = session.Messages.Single(message => message.Id == "msg-reasoning-pending").Parts
            .OfType<OpenCodeReasoningMessagePart>().Single();
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(startedAt), afterConflict.StartedAt);
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(completedAt), afterConflict.CompletedAt);

        server.SetMessages(server.SessionId,
        [
            server.CreateReasoningMessage("msg-reasoning-pending", "reasoning", "msg-user"),
        ]);
        await InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.Transcript, CancellationToken.None);
        var afterMissingTiming = session.Messages.Single(message => message.Id == "msg-reasoning-pending").Parts
            .OfType<OpenCodeReasoningMessagePart>().Single();
        Assert.Equal(afterConflict.StartedAt, afterMissingTiming.StartedAt);
        Assert.Equal(afterConflict.CompletedAt, afterMissingTiming.CompletedAt);
    }

    [Fact]
    public async Task SuccessfulLiveDeltaAppliesWithoutHttpRepair()
    {
        using var server = new FakeOpenCodeServer();
        server.SetStatus(server.SessionId, new { type = "busy" });
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-user", "stream"),
            server.CreateAssistantMessage("msg-stream", string.Empty, "msg-user"),
        ]);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => server.CountRequests("/session/status") >= 1, TimeSpan.FromSeconds(3));
        await WaitUntilAsync(() => session.Messages.Any(message => message.Id == "msg-stream"), TimeSpan.FromSeconds(3));

        var windowRequests = server.CountRequests($"/session/{session.SessionId}/transcript_window");
        var statusRequests = server.CountRequests("/session/status");
        var turnsRequests = server.CountRequests($"/session/{session.SessionId}/turns");
        var childrenRequests = server.CountRequests($"/session/{session.SessionId}/children");
        var sessionInfoRequests = server.CountRequests($"/session/{session.SessionId}");
        var todoRequests = server.CountRequests($"/session/{session.SessionId}/todo");

        server.PushEvent("message.part.delta", new
        {
            sessionID = session.SessionId,
            messageID = "msg-stream",
            partID = "0",
            field = "text",
            delta = "hello streaming",
        });

        await WaitUntilAsync(
            () => session.Messages.Any(message => message.Id == "msg-stream"
                && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "hello streaming")),
            TimeSpan.FromSeconds(3));
        await Task.Delay(250);

        Assert.Equal(windowRequests, server.CountRequests($"/session/{session.SessionId}/transcript_window"));
        Assert.Equal(statusRequests, server.CountRequests("/session/status"));
        Assert.Equal(todoRequests, server.CountRequests($"/session/{session.SessionId}/todo"));
        Assert.Equal(turnsRequests, server.CountRequests($"/session/{session.SessionId}/turns"));
        Assert.Equal(childrenRequests, server.CountRequests($"/session/{session.SessionId}/children"));
        Assert.Equal(sessionInfoRequests, server.CountRequests($"/session/{session.SessionId}"));
    }

    [Theory]
    [InlineData("server.instance.disposed")]
    [InlineData("global.disposed")]
    public async Task AdvancedTerminalServerEventStopsReconnectAndPolling(string eventType)
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => server.EventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
        server.PushEvent(eventType, new { });

        await WaitUntilAsync(() => session.State == OpenCodeSessionState.Faulted, TimeSpan.FromSeconds(3));
        await Task.Delay(100);
        var requestsAfterTerminal = server.RequestPaths.Count;
        await Task.Delay(500);
        Assert.Single(server.EventRequestPaths);
        Assert.Equal(requestsAfterTerminal, server.RequestPaths.Count);
    }

    [Fact]
    public async Task RunningTaskToolStateMetadataPublishesLiveChildSessionReferenceBeforeChildrenRefresh()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-user", "spawn a subagent"),
            server.CreateAssistantMessage("msg-task", string.Empty, "msg-user"),
        ]);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => session.Messages.Any(message => message.Id == "msg-task"), TimeSpan.FromSeconds(3));
        var childrenRequests = server.CountRequests($"/session/{session.SessionId}/children");
        var observedCapabilities = new ConcurrentQueue<IReadOnlyList<OpenCodeSessionReference>>();
        session.Changed += (_, args) =>
        {
            if (args.Kind.HasFlag(OpenCodeSessionChangeKind.Capabilities))
            {
                observedCapabilities.Enqueue(session.Capabilities.ChildSessions);
            }
        };

        server.PushEvent("message.part.updated", new
        {
            sessionID = session.SessionId,
            part = new
            {
                id = "part-task-live",
                messageID = "msg-task",
                type = "tool",
                callID = "call-task-live",
                tool = "task",
                state = new
                {
                    status = "running",
                    title = "Running subagent",
                    metadata = new
                    {
                        sessionId = "child-live",
                        title = "Live child",
                        agent = "explore",
                        model = new
                        {
                            providerID = "opencode",
                            modelID = "gpt-5-nano",
                        },
                    },
                },
            },
        });

        await WaitUntilAsync(
            () => session.Capabilities.ChildSessions.Any(reference => string.Equals(reference.SessionId, "child-live", StringComparison.Ordinal)),
            TimeSpan.FromSeconds(3));

        var child = Assert.Single(session.Capabilities.ChildSessions.Where(reference => string.Equals(reference.SessionId, "child-live", StringComparison.Ordinal)));
        Assert.Equal(session.SessionId, child.ParentSessionId);
        Assert.Equal("Live child", child.Title);
        Assert.Equal("explore", child.Agent);
        Assert.Equal("opencode", child.Model?.ProviderId);
        Assert.Equal("gpt-5-nano", child.Model?.ModelId);
        Assert.Equal("msg-task", child.SourceMessageId);
        Assert.Equal("call-task-live", child.SourceToolCallId);
        Assert.Contains(observedCapabilities, items => items.Any(reference => string.Equals(reference.SessionId, "child-live", StringComparison.Ordinal)));
        Assert.Equal(childrenRequests, server.CountRequests($"/session/{session.SessionId}/children"));
    }

    [Fact]
    public async Task RunningTaskToolStateMetadataSessionIDPublishesLifecycleFacts()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-user", "spawn a subagent"),
            server.CreateAssistantMessage("msg-task", string.Empty, "msg-user"),
        ]);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => session.Messages.Any(message => message.Id == "msg-task"), TimeSpan.FromSeconds(3));

        server.PushEvent("message.part.updated", new
        {
            sessionID = session.SessionId,
            part = new
            {
                id = "part-task-live",
                messageID = "msg-task",
                type = "tool",
                callID = "call-task-live",
                tool = "task",
                state = new
                {
                    status = "running",
                    title = "Running subagent",
                    metadata = new
                    {
                        sessionID = "child-live",
                    },
                },
            },
        });
        await WaitUntilAsync(() => session.ChildTaskLifecycles.Count == 1, TimeSpan.FromSeconds(3));

        var first = Assert.Single(session.ChildTaskLifecycles);
        await Task.Delay(25);
        var second = Assert.Single(session.ChildTaskLifecycles);

        Assert.Equal(first.Timestamp, second.Timestamp);
        Assert.Equal(first, second);
    }

    [Fact(Skip = "Child-session event fanout is supported and covered only by the managed-global topology.")]
    public async Task SafeChildToolEventPublishesSummaryOnlyTaskActivity()
    {
        using var server = new FakeOpenCodeServer();
        server.RejectFilteredEventStreams();
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => server.EventRequestPaths.Any(path => path == "/event"), TimeSpan.FromSeconds(3));

        server.SetMessages(session.SessionId, [server.CreateTaskMessage("msg-task", "call-task-live", "child-live", session.SessionId)]);
        server.SetExactTaskChildSessions(("msg-task", "call-task-live", "child-live", session.SessionId));
        await InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.Transcript, CancellationToken.None);
        await WaitUntilAsync(() => session.ChildTaskLifecycles.Count == 1, TimeSpan.FromSeconds(3));

        server.PushEvent("message.part.updated", new
        {
            sessionID = "unknown-child",
            part = new
            {
                id = "part-bash-unknown",
                messageID = "child-msg-unknown",
                type = "tool",
                callID = "call-bash-unknown",
                tool = "bash",
                state = new
                {
                    status = "running",
                    title = "Should fail closed",
                },
            },
        });
        await Task.Delay(100);
        Assert.Empty(session.ChildTaskActivitySummaries);

        server.PushEvent("message.part.updated", new
        {
            sessionID = "child-live",
            part = new
            {
                id = "part-bash-child",
                messageID = "child-msg-1",
                type = "tool",
                callID = "call-bash-child",
                tool = "bash",
                state = new
                {
                    status = "running",
                },
            },
        });

        await WaitUntilAsync(() => session.ChildTaskActivitySummaries.ContainsKey(new OpenCodeSessionBoundTaskKey(session.SessionId, "msg-task", "call-task-live")), TimeSpan.FromSeconds(3));
        var summary = session.ChildTaskActivitySummaries[new OpenCodeSessionBoundTaskKey(session.SessionId, "msg-task", "call-task-live")];
        Assert.Equal(OpenCodeTaskActivitySummaryKind.ToolCallCount, summary.Kind);
        Assert.Equal(1, summary.ToolCallCount);
        Assert.Equal(OpenCodeToolStatus.Running, summary.Status);
        Assert.Null(summary.Title);

        server.PushEvent("message.part.updated", new
        {
            sessionID = "unknown-child-after-summary",
            part = new
            {
                id = "unknown-part-after-summary",
                messageID = "unknown-message-after-summary",
                type = "tool",
                callID = "unknown-call-after-summary",
                tool = "bash",
                state = new { status = "running", title = "Must not clear another task" },
            },
        });
        await Task.Delay(100);
        Assert.Equal(summary, session.ChildTaskActivitySummaries[new OpenCodeSessionBoundTaskKey(session.SessionId, "msg-task", "call-task-live")]);

        server.PushEvent("message.updated", new
        {
            sessionID = "child-live",
            info = new
            {
                id = "child-msg-aggregate-count",
                sessionID = "child-live",
                parts = new object[]
                {
                    new
                    {
                        id = "part-aggregate-count-1",
                        messageID = "child-msg-aggregate-count",
                        type = "tool",
                        callID = "call-aggregate-count-1",
                        tool = "bash",
                        state = new
                        {
                            status = "running",
                        },
                    },
                    new
                    {
                        id = "part-aggregate-count-2",
                        messageID = "child-msg-aggregate-count",
                        type = "tool",
                        callID = "call-aggregate-count-2",
                        tool = "read",
                        state = new
                        {
                            status = "queued-somewhere",
                            title = "Untitled aggregate fallback candidate",
                        },
                    },
                },
            },
        });
        await Task.Delay(100);
        Assert.Equal(summary, session.ChildTaskActivitySummaries[new OpenCodeSessionBoundTaskKey(session.SessionId, "msg-task", "call-task-live")]);

        foreach (var index in new[] { 1, 2 })
        {
            server.PushEvent("message.part.updated", new
            {
                sessionID = "child-live",
                part = new
                {
                    id = $"part-canonical-count-{index}",
                    messageID = "child-msg-canonical-count",
                    type = "tool",
                    callID = $"call-canonical-count-{index}",
                    tool = index == 1 ? "bash" : "read",
                    state = new { status = "running" },
                },
            });
        }

        await WaitUntilAsync(
            () => session.ChildTaskActivitySummaries.TryGetValue(new OpenCodeSessionBoundTaskKey(session.SessionId, "msg-task", "call-task-live"), out var canonicalCount)
                && canonicalCount.Kind == OpenCodeTaskActivitySummaryKind.ToolCallCount
                && canonicalCount.ToolCallCount == 3,
            TimeSpan.FromSeconds(3));

        var longCommand = "first line\n" + new string('x', 10_000) + "\tlast\u0001";
        server.PushEvent("message.part.updated", new
        {
            sessionID = "child-live",
            part = new
            {
                id = "part-bash-child-multiline",
                messageID = "child-msg-2",
                type = "tool",
                callID = "call-bash-child",
                tool = "bash\nhelper\u0001",
                state = new
                {
                    status = "running",
                    title = longCommand,
                },
            },
        });

        await WaitUntilAsync(() => session.ChildTaskActivitySummaries[new OpenCodeSessionBoundTaskKey(session.SessionId, "msg-task", "call-task-live")].ToolName == "bash helper", TimeSpan.FromSeconds(3));
        summary = session.ChildTaskActivitySummaries[new OpenCodeSessionBoundTaskKey(session.SessionId, "msg-task", "call-task-live")];
        Assert.Equal("bash helper", summary.ToolName);
        Assert.NotNull(summary.Title);
        Assert.DoesNotContain('\n', summary.Title!);
        Assert.DoesNotContain('\t', summary.Title!);
        Assert.DoesNotContain(summary.Title!, static character => char.IsControl(character));
        Assert.True(summary.Title.Length <= 160);
        Assert.EndsWith("…", summary.Title);

        server.PushEvent("message.part.updated", new
        {
            sessionID = "child-live",
            part = new
            {
                id = "part-bash-child-multiline",
                messageID = "child-msg-2",
                type = "tool",
                callID = "call-bash-child",
                tool = "bash",
                state = new
                {
                    status = "completed",
                    title = "Finished should persist",
                },
            },
        });
        await WaitUntilAsync(
            () => session.ChildTaskActivitySummaries.TryGetValue(new OpenCodeSessionBoundTaskKey(session.SessionId, "msg-task", "call-task-live"), out var completed)
                && completed.Status == OpenCodeToolStatus.Completed
                && completed.Title == "Finished should persist",
            TimeSpan.FromSeconds(3));

        server.PushEvent("session.status", new
        {
            sessionID = "child-live",
            status = new
            {
                type = "idle",
            },
        });
        await Task.Delay(100);
        Assert.True(session.ChildTaskActivitySummaries.TryGetValue(new OpenCodeSessionBoundTaskKey(session.SessionId, "msg-task", "call-task-live"), out summary));
        Assert.Equal(OpenCodeToolStatus.Completed, summary.Status);
        Assert.Equal("Finished should persist", summary.Title);

        server.PushEvent("session.status", new
        {
            sessionID = "child-live",
            status = new
            {
                type = "retry",
                attempt = 2,
                message = "warming provider",
            },
        });
        await WaitUntilAsync(
            () => session.ChildTaskActivitySummaries.TryGetValue(new OpenCodeSessionBoundTaskKey(session.SessionId, "msg-task", "call-task-live"), out var retry)
                && retry.Kind == OpenCodeTaskActivitySummaryKind.Retry
                && retry.RetryAttempt == 2
                && retry.Title == "warming provider",
            TimeSpan.FromSeconds(3));

        server.PushEvent("session.status", new
        {
            sessionID = "child-live",
            status = new
            {
                type = "idle",
            },
        });
        await WaitUntilAsync(
            () => session.ChildTaskActivitySummaries.TryGetValue(new OpenCodeSessionBoundTaskKey(session.SessionId, "msg-task", "call-task-live"), out var retained)
                && retained.Status == OpenCodeToolStatus.Completed
                && retained.Title == "Finished should persist",
            TimeSpan.FromSeconds(3));

        server.PushEvent("message.part.updated", new
        {
            sessionID = "child-live",
            part = new
            {
                id = "part-bash-child-again",
                messageID = "child-msg-3",
                type = "tool",
                callID = "call-bash-child",
                tool = "bash",
                state = new
                {
                    status = "running",
                    title = "Back to active",
                },
            },
        });
        await WaitUntilAsync(
            () => session.ChildTaskActivitySummaries.TryGetValue(new OpenCodeSessionBoundTaskKey(session.SessionId, "msg-task", "call-task-live"), out var active)
                && active.Kind == OpenCodeTaskActivitySummaryKind.Tool
                && active.Status == OpenCodeToolStatus.Running
                && active.Title == "Back to active",
            TimeSpan.FromSeconds(3));

        server.PushEvent("message.updated", new
        {
            sessionID = "child-live",
            info = new
            {
                id = "child-msg-aggregate-titled",
                sessionID = "child-live",
                parts = new object[]
                {
                    new
                    {
                        id = "part-aggregate-earlier",
                        messageID = "child-msg-aggregate-titled",
                        type = "tool",
                        callID = "call-aggregate-earlier",
                        tool = "bash",
                        state = new
                        {
                            status = "running",
                            title = "Aggregate earlier",
                        },
                    },
                    new
                    {
                        id = "part-aggregate-titleless",
                        messageID = "child-msg-aggregate-titled",
                        type = "tool",
                        callID = "call-aggregate-titleless",
                        tool = "read",
                        state = new
                        {
                            status = "running",
                        },
                    },
                    new
                    {
                        id = "part-aggregate-latest",
                        messageID = "child-msg-aggregate-titled",
                        type = "tool",
                        callID = "call-aggregate-latest",
                        tool = "edit",
                        state = new
                        {
                            status = "completed",
                            title = "Aggregate latest titled",
                        },
                    },
                    new
                    {
                        id = "part-aggregate-unknown",
                        messageID = "child-msg-aggregate-titled",
                        type = "tool",
                        callID = "call-aggregate-unknown",
                        tool = "bash",
                        state = new
                        {
                            status = "queued-somewhere",
                            title = "Unknown aggregate should not win",
                        },
                    },
                },
            },
        });
        await Task.Delay(100);
        Assert.Equal("Back to active", session.ChildTaskActivitySummaries[new OpenCodeSessionBoundTaskKey(session.SessionId, "msg-task", "call-task-live")].Title);

        server.PushEvent("message.part.updated", new
        {
            sessionID = "child-live",
            part = new
            {
                id = "part-canonical-latest",
                messageID = "child-msg-canonical-latest",
                type = "tool",
                callID = "call-canonical-latest",
                tool = "edit",
                state = new { status = "completed", title = "Canonical latest titled" },
            },
        });
        await WaitUntilAsync(
            () => session.ChildTaskActivitySummaries.TryGetValue(new OpenCodeSessionBoundTaskKey(session.SessionId, "msg-task", "call-task-live"), out var canonicalTitled)
                && canonicalTitled.Kind == OpenCodeTaskActivitySummaryKind.Tool
                && canonicalTitled.Status == OpenCodeToolStatus.Completed
                && canonicalTitled.ToolName == "edit"
                && canonicalTitled.Title == "Canonical latest titled",
            TimeSpan.FromSeconds(3));

        server.PushEvent("message.part.updated", new
        {
            sessionID = "child-live",
            part = new
            {
                id = "part-bash-child-unknown",
                messageID = "child-msg-3",
                type = "tool",
                callID = "call-bash-child",
                tool = "bash",
                state = new
                {
                    status = "queued-somewhere",
                    title = "Unknown should hide",
                },
            },
        });
        await Task.Delay(150);
        Assert.True(session.ChildTaskActivitySummaries.TryGetValue(new OpenCodeSessionBoundTaskKey(session.SessionId, "msg-task", "call-task-live"), out summary));
        Assert.Equal(OpenCodeTaskActivitySummaryKind.Tool, summary.Kind);
        Assert.Equal(OpenCodeToolStatus.Completed, summary.Status);
        Assert.Equal("edit", summary.ToolName);
        Assert.Equal("Canonical latest titled", summary.Title);

        server.PushEvent("message.part.updated", new
        {
            sessionID = session.SessionId,
            part = new
            {
                id = "part-task-live",
                messageID = "msg-task",
                type = "tool",
                callID = "call-task-live",
                tool = "task",
                state = new
                {
                    status = "completed",
                    title = "Task done",
                    metadata = new
                    {
                        sessionID = "child-live",
                    },
                },
            },
        });
        await WaitUntilAsync(() => session.ChildTaskActivitySummaries.Count == 0, TimeSpan.FromSeconds(3));
    }

    [Fact(Skip = "Child-session event fanout is supported and covered only by the managed-global topology.")]
    public async Task ChildActivityUsesCanonicalPartEventsAndRejectsMessagePartArrays()
    {
        using var server = new FakeOpenCodeServer();
        server.RejectFilteredEventStreams();
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => server.EventRequestPaths.Any(path => path == "/event"), TimeSpan.FromSeconds(3));
        server.SetMessages(session.SessionId, [server.CreateTaskMessage("msg-task", "call-task", "child-order", session.SessionId)]);
        server.SetExactTaskChildSessions(("msg-task", "call-task", "child-order", session.SessionId));
        await InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.Transcript, CancellationToken.None);
        var taskKey = new OpenCodeSessionBoundTaskKey(session.SessionId, "msg-task", "call-task");

        server.PushEvent("message.part.updated", new
        {
            sessionID = "child-order",
            part = new
            {
                type = "tool",
                id = "message-newer",
                messageID = "message-newer",
                callID = "call-newer",
                tool = "edit",
                time = new { created = 2_000L },
                state = new { status = "running", title = "Canonical newer" },
            },
        });
        await WaitUntilAsync(
            () => session.ChildTaskActivitySummaries.TryGetValue(taskKey, out var summary)
                && summary.Title == "Canonical newer",
            TimeSpan.FromSeconds(3));

        server.PushEvent("message.part.updated", new
        {
            sessionID = "child-order",
            part = new
            {
                type = "tool",
                id = "part-older",
                messageID = "message-older-z",
                sessionID = "child-order",
                callID = "call-older",
                tool = "bash",
                time = new { created = 1_000L },
                state = new { status = "running", title = "Late-delivered older" },
            },
        });
        await Task.Delay(100);
        Assert.Equal("Canonical newer", session.ChildTaskActivitySummaries[taskKey].Title);

        server.PushEvent("message.updated", new
        {
            sessionID = "child-order",
            info = new
            {
                id = "message-foreign-part",
                sessionID = "child-order",
                time = new { created = 3_000L },
                parts = new object[]
                {
                    new
                    {
                        id = "part-foreign",
                        messageID = "message-foreign-part",
                        sessionID = "foreign-child",
                        type = "tool",
                        callID = "call-foreign",
                        tool = "bash",
                        state = new { status = "running", title = "Foreign owner" },
                    },
                },
            },
        });
        server.PushEvent("message.updated", new
        {
            sessionID = "child-order",
            info = new Dictionary<string, object?>
            {
                ["id"] = "message-alias",
                ["sessionID"] = "child-order",
                ["sessionId"] = "child-order",
                ["time"] = new { created = 4_000L },
                ["parts"] = new object[]
                {
                    new { id = "part-alias", type = "tool", callID = "call-alias", tool = "bash", state = new { status = "running", title = "Duplicate owner alias" } },
                },
            },
        });
        server.PushEvent("message.updated", new
        {
            sessionID = "child-order",
            parts = new object[]
            {
                new { id = "part-outer", type = "tool", callID = "call-outer", tool = "bash", state = new { status = "running", title = "Ambiguous outer container" } },
            },
            info = new
            {
                id = "message-containers",
                sessionID = "child-order",
                time = new { created = 5_000L },
                parts = new object[]
                {
                    new { id = "part-inner", type = "tool", callID = "call-inner", tool = "bash", state = new { status = "running", title = "Ambiguous inner container" } },
                },
            },
        });
        await Task.Delay(150);

        Assert.Equal("Canonical newer", session.ChildTaskActivitySummaries[taskKey].Title);
    }

    [Fact]
    public async Task TaskMetadataDiagnosticsTokenizeChildIdentifiersAtCapture()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-user", "spawn a subagent"),
            server.CreateAssistantMessage("msg-task", string.Empty, "msg-user"),
        ]);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => session.Messages.Any(message => message.Id == "msg-task"), TimeSpan.FromSeconds(3));
        const string sentinel = "ordinary-child-diagnostic-sentinel";

        server.PushEvent("message.part.updated", new
        {
            sessionID = session.SessionId,
            part = new
            {
                id = "part-task",
                messageID = "msg-task",
                type = "tool",
                callID = "call-task",
                tool = "task",
                state = new
                {
                    status = "running",
                    metadata = new { sessionID = sentinel, parentSessionID = session.SessionId },
                },
            },
        });
        await WaitUntilAsync(
            () => session.ExportTaskMetadataTransitions(100).Any(transition =>
                transition.AuthoritativeChildSessionPresent && transition.ToolCallId == "call-task"),
            TimeSpan.FromSeconds(3));

        var transitions = session.ExportTaskMetadataTransitions(100);
        var transition = Assert.Single(transitions, item =>
            item.AuthoritativeChildSessionPresent && item.ToolCallId == "call-task");
        Assert.StartsWith("childSession:", transition.ChildSessionId, StringComparison.Ordinal);
        Assert.DoesNotContain(sentinel, JsonSerializer.Serialize(transitions), StringComparison.Ordinal);
    }

    [Fact]
    public async Task CompletedFreshExactTaskFreezesReceiptAndResumedReuseCannotInheritSummary()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        const string childSessionId = "child-receipt";
        var firstKey = new OpenCodeSessionBoundTaskKey(session.SessionId, "msg-task-first", "call-task-first");
        server.SetMessages(childSessionId,
        [
            new
            {
                info = new
                {
                    id = "child-user",
                    role = "user",
                    sessionID = childSessionId,
                    time = new { created = 1_000L },
                },
                parts = new object[]
                {
                    new
                    {
                        id = "child-user-text",
                        type = "text",
                        messageID = "child-user",
                        sessionID = childSessionId,
                    },
                },
            },
            new
            {
                info = new
                {
                    id = "child-assistant",
                    role = "assistant",
                    sessionID = childSessionId,
                    time = new { created = 2_000L, completed = 4_000L },
                },
                parts = new object[]
                {
                    new
                    {
                        id = "child-tool-glob",
                        type = "tool",
                        callID = "call-child-tool-glob",
                        tool = "glob",
                        messageID = "child-assistant",
                        sessionID = childSessionId,
                    },
                },
            },
        ]);
        var firstTaskMessage = server.CreateTaskMessage(
            "msg-task-first",
            "call-task-first",
            childSessionId,
            session.SessionId,
            status: "completed",
            createdAtMilliseconds: 10_000);
        server.SetMessages(session.SessionId, [firstTaskMessage]);
        server.SetExactTaskChildSessions(("msg-task-first", "call-task-first", childSessionId, session.SessionId));

        await InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.Transcript, CancellationToken.None);
        var exactLifecycle = Assert.Single(session.ChildTaskLifecycles, lifecycle =>
            lifecycle.SourceMessageId == firstKey.SourceMessageId && lifecycle.ToolCallId == firstKey.ToolCallId);
        Assert.Equal(OpenCodeTaskBindingAuthority.ExactLiveOrigin, exactLifecycle.Authority);
        Assert.Equal(OpenCodeTaskInputClassification.Fresh, exactLifecycle.InputClassification);
        Assert.Equal(OpenCodeToolStatus.Completed, exactLifecycle.Status);
        Assert.Equal("general", exactLifecycle.OriginAgent);
        Assert.False(exactLifecycle.OriginBackground);
        var exactChild = Assert.Single(session.Capabilities.ChildSessions, child => child.SessionId == childSessionId);
        Assert.Equal(firstKey.ParentSessionId, exactChild.TaskOrigin?.ParentSessionId);
        Assert.Equal(firstKey.SourceMessageId, exactChild.TaskOrigin?.SourceMessageId);
        Assert.Equal(firstKey.ToolCallId, exactChild.TaskOrigin?.ToolCallId);
        Assert.Equal("general", exactChild.TaskOrigin?.Agent);
        Assert.False(exactChild.TaskOrigin?.Background);
        await WaitUntilAsync(
            () => server.CountRequests($"/session/{childSessionId}/message") > 0,
            TimeSpan.FromSeconds(3));
        await WaitUntilAsync(
            () => session.ChildTaskActivitySummaries.TryGetValue(firstKey, out var summary)
                && summary.Kind == OpenCodeTaskActivitySummaryKind.FinalSummary,
            TimeSpan.FromSeconds(3));

        var frozen = session.ChildTaskActivitySummaries[firstKey];
        Assert.Equal(1, frozen.ToolCallCount);
        Assert.Equal(TimeSpan.FromSeconds(3), frozen.Duration);
        Assert.Null(session.LastError);
        var childMessageRequests = server.CountRequests($"/session/{childSessionId}/message");
        Assert.Equal(1, childMessageRequests);

        var resumedMessage = new
        {
            info = new
            {
                id = "msg-task-resumed",
                role = "assistant",
                agent = "assistant",
                time = new { created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() },
                model = new { providerID = "opencode", modelID = "gpt-5-nano" },
            },
            parts = new object[]
            {
                new
                {
                    type = "tool",
                    callID = "call-task-resumed",
                    tool = "task",
                    state = new
                    {
                        status = "completed",
                        title = "Resumed task",
                        input = new
                        {
                            description = "resume existing child",
                            subagent_type = "general",
                            task_id = childSessionId,
                        },
                        output = "done",
                        metadata = new
                        {
                            sessionID = childSessionId,
                            parentSessionID = session.SessionId,
                            foreground = true,
                        },
                    },
                },
            },
        };
        var resumedKey = new OpenCodeSessionBoundTaskKey(session.SessionId, "msg-task-resumed", "call-task-resumed");
        server.SetMessages(
            childSessionId,
            [
                new
                {
                    info = new
                    {
                        id = "child-mutated",
                        role = "assistant",
                        sessionID = childSessionId,
                        time = new { created = 5_000L, completed = 6_000L },
                    },
                    parts = new object[]
                    {
                        new { id = "mutated-one", type = "tool", tool = "bash", messageID = "child-mutated", sessionID = childSessionId },
                        new { id = "mutated-two", type = "tool", tool = "read", messageID = "child-mutated", sessionID = childSessionId },
                    },
                },
            ]);
        server.SetMessages(
            session.SessionId,
            [
                firstTaskMessage,
                resumedMessage,
            ]);
        server.SetExactTaskChildSessions(("msg-task-resumed", "call-task-resumed", childSessionId, session.SessionId));

        await InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.Transcript, CancellationToken.None);
        await Task.Delay(150);

        Assert.Equal(childMessageRequests, server.CountRequests($"/session/{childSessionId}/message"));
        Assert.Equal(frozen, session.ChildTaskActivitySummaries[firstKey]);
        Assert.False(session.ChildTaskActivitySummaries.ContainsKey(resumedKey));
        var receiptLifecycle = Assert.Single(session.ChildTaskLifecycles, lifecycle =>
            lifecycle.Authority == OpenCodeTaskBindingAuthority.VerifiedCompletedReceipt
            && lifecycle.SourceMessageId == firstKey.SourceMessageId
            && lifecycle.ToolCallId == firstKey.ToolCallId);
        Assert.Equal(string.Empty, receiptLifecycle.ChildSession.SessionId);
        Assert.Null(receiptLifecycle.ChildSession.TaskOrigin);
        Assert.DoesNotContain(childSessionId, JsonSerializer.Serialize(receiptLifecycle), StringComparison.Ordinal);
        Assert.Contains(session.ChildTaskLifecycles, lifecycle =>
            lifecycle.Authority == OpenCodeTaskBindingAuthority.ExactLiveOrigin
            && lifecycle.InputClassification == OpenCodeTaskInputClassification.Supplied
            && lifecycle.SourceMessageId == resumedKey.SourceMessageId
            && lifecycle.ToolCallId == resumedKey.ToolCallId);

        server.SetMessages(
            session.SessionId,
            [
                server.CreateTaskMessage(
                    "msg-task-first",
                    "call-task-first",
                    childSessionId,
                    session.SessionId,
                    status: "completed",
                    description: "Revised first task",
                    createdAtMilliseconds: 10_000),
                resumedMessage,
            ]);
        await InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.Transcript, CancellationToken.None);
        Assert.False(session.ChildTaskActivitySummaries.ContainsKey(firstKey));
        Assert.DoesNotContain(session.ChildTaskLifecycles, lifecycle =>
            lifecycle.Authority == OpenCodeTaskBindingAuthority.VerifiedCompletedReceipt
            && lifecycle.SourceMessageId == firstKey.SourceMessageId
            && lifecycle.ToolCallId == firstKey.ToolCallId);

        server.SetMessages(session.SessionId, [resumedMessage]);
        await InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.Transcript, CancellationToken.None);

        Assert.False(session.ChildTaskActivitySummaries.ContainsKey(firstKey));
        Assert.DoesNotContain(session.ChildTaskLifecycles, lifecycle =>
            lifecycle.SourceMessageId == firstKey.SourceMessageId
            && lifecycle.ToolCallId == firstKey.ToolCallId);
    }

    [Fact]
    public async Task RunningTaskToolStateMetadataPublishesThreeActiveLifecycleFactsBeforeChildrenRefresh()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-user", "spawn subagents"),
            server.CreateAssistantMessage("msg-task", string.Empty, "msg-user"),
        ]);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => session.Messages.Any(message => message.Id == "msg-task"), TimeSpan.FromSeconds(3));
        var childrenRequests = server.CountRequests($"/session/{session.SessionId}/children");

        for (var index = 1; index <= 3; index++)
        {
            server.PushEvent("message.part.updated", new
            {
                sessionId = session.SessionId,
                part = new
                {
                    id = $"part-task-{index}",
                    messageID = "msg-task",
                    type = "tool",
                    callID = $"call-task-{index}",
                    tool = "task",
                    state = new
                    {
                        status = "running",
                        title = $"Running subagent {index}",
                        metadata = new
                        {
                            sessionId = $"child-live-{index}",
                            parentSessionId = session.SessionId,
                            title = $"Live child {index}",
                        },
                    },
                },
            });
        }

        await WaitUntilAsync(() => session.ChildTaskLifecycles.Count == 3, TimeSpan.FromSeconds(3));

        Assert.Equal(["child-live-1", "child-live-2", "child-live-3"], session.ChildTaskLifecycles.Select(item => item.ChildSession.SessionId).OrderBy(static id => id).ToArray());
        Assert.All(session.ChildTaskLifecycles, lifecycle =>
        {
            Assert.Equal(session.SessionId, lifecycle.ParentSessionId);
            Assert.Equal("msg-task", lifecycle.SourceMessageId);
            Assert.Equal(OpenCodeToolStatus.Running, lifecycle.Status);
            Assert.StartsWith("call-task-", lifecycle.ToolCallId, StringComparison.Ordinal);
        });
        Assert.Equal(3, session.Capabilities.ChildSessions.Count(reference => reference.SessionId.StartsWith("child-live-", StringComparison.Ordinal)));
        Assert.Equal(childrenRequests, server.CountRequests($"/session/{session.SessionId}/children"));
    }

    [Fact]
    public async Task RunningTaskToolStateMetadataWinsOverConflictingTopLevelMetadata()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-user", "spawn a subagent"),
            server.CreateAssistantMessage("msg-task", string.Empty, "msg-user"),
        ]);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => session.Messages.Any(message => message.Id == "msg-task"), TimeSpan.FromSeconds(3));

        server.PushEvent("message.part.updated", new
        {
            sessionID = session.SessionId,
            part = new
            {
                id = "part-task-conflict",
                messageID = "msg-task",
                type = "tool",
                callID = "call-task-conflict",
                tool = "task",
                state = new
                {
                    status = "running",
                    title = "Running subagent",
                    metadata = new
                    {
                        sessionId = "child-state",
                        parentSessionId = session.SessionId,
                        title = "State child",
                    },
                },
                metadata = new
                {
                    sessionId = "child-top-level",
                    parentSessionId = session.SessionId,
                    title = "Top-level child",
                },
            },
        });

        await WaitUntilAsync(() => session.ChildTaskLifecycles.Count == 1, TimeSpan.FromSeconds(3));

        var lifecycle = Assert.Single(session.ChildTaskLifecycles);
        Assert.Equal("child-state", lifecycle.ChildSession.SessionId);
        Assert.Equal("State child", lifecycle.ChildSession.Title);
        Assert.DoesNotContain(session.Capabilities.ChildSessions, reference => reference.SessionId == "child-top-level");
    }

    [Fact]
    public async Task RunningTaskToolTopLevelMetadataIsLegacyFallbackWhenStateMetadataHasNoChildId()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-user", "spawn a subagent"),
            server.CreateAssistantMessage("msg-task", string.Empty, "msg-user"),
        ]);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => session.Messages.Any(message => message.Id == "msg-task"), TimeSpan.FromSeconds(3));

        server.PushEvent("message.part.updated", new
        {
            sessionID = session.SessionId,
            part = new
            {
                id = "part-task-fallback",
                messageID = "msg-task",
                type = "tool",
                callID = "call-task-fallback",
                tool = "task",
                state = new
                {
                    status = "running",
                    title = "Running subagent",
                    metadata = new
                    {
                        title = "State metadata without child id",
                    },
                },
                metadata = new
                {
                    sessionId = "child-top-level",
                    parentSessionId = session.SessionId,
                    title = "Top-level child",
                },
            },
        });

        await WaitUntilAsync(() => session.ChildTaskLifecycles.Count == 1, TimeSpan.FromSeconds(3));

        var lifecycle = Assert.Single(session.ChildTaskLifecycles);
        Assert.Equal("child-top-level", lifecycle.ChildSession.SessionId);
        Assert.Equal("Top-level child", lifecycle.ChildSession.Title);
    }

    [Fact]
    public async Task TerminalTaskToolMetadataPreservesParentRowOutputAndErrorFacts()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-user", "spawn a subagent"),
            server.CreateAssistantMessage("msg-task", string.Empty, "msg-user"),
        ]);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => session.Messages.Any(message => message.Id == "msg-task"), TimeSpan.FromSeconds(3));

        server.PushEvent("message.part.updated", new
        {
            sessionID = session.SessionId,
            part = new
            {
                id = "part-task-live",
                messageID = "msg-task",
                type = "tool",
                callID = "call-task-live",
                tool = "task",
                state = new
                {
                    status = "completed",
                    title = "Completed subagent",
                    input = new { prompt = "inspect" },
                    output = "parent row output",
                },
                metadata = new
                {
                    sessionId = "child-live",
                    parentSessionId = session.SessionId,
                },
            },
        });

        await WaitUntilAsync(() => session.ChildTaskLifecycles.Any(lifecycle => lifecycle.Status == OpenCodeToolStatus.Completed), TimeSpan.FromSeconds(3));
        var completedTool = session.Messages.SelectMany(message => message.Parts.OfType<OpenCodeToolMessagePart>()).Single(part => part.CallId == "call-task-live");
        Assert.Equal(OpenCodeToolStatus.Completed, completedTool.Status);
        Assert.Equal("parent row output", completedTool.Summary);
        Assert.Contains("inspect", completedTool.Input, StringComparison.Ordinal);

        server.PushEvent("message.part.updated", new
        {
            sessionID = session.SessionId,
            part = new
            {
                id = "part-task-error",
                messageID = "msg-task",
                type = "tool",
                callID = "call-task-error",
                tool = "task",
                state = new
                {
                    status = "error",
                    title = "Errored subagent",
                    error = "parent row error",
                },
                metadata = new
                {
                    sessionId = "child-error",
                    parentSessionId = session.SessionId,
                },
            },
        });

        await WaitUntilAsync(() => session.ChildTaskLifecycles.Any(lifecycle => lifecycle.Status == OpenCodeToolStatus.Error), TimeSpan.FromSeconds(3));
        var erroredTool = session.Messages.SelectMany(message => message.Parts.OfType<OpenCodeToolMessagePart>()).Single(part => part.CallId == "call-task-error");
        Assert.Equal(OpenCodeToolStatus.Error, erroredTool.Status);
        Assert.Equal("parent row error", erroredTool.ErrorText);
    }

    [Fact]
    public async Task RunningTaskToolWithoutMetadataDoesNotInferLifecycleFromChildReferenceSourceIds()
    {
        using var server = new FakeOpenCodeServer();
        server.SetChildrenPayload(new object[]
        {
            new
            {
                id = "child-live",
                parentSessionId = server.SessionId,
                title = "Live child",
                messageID = "msg-task",
                callID = "call-task-live",
            },
        });
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-user", "spawn a subagent"),
            server.CreateAssistantMessage("msg-task", string.Empty, "msg-user"),
        ]);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => session.Capabilities.ChildSessions.Any(reference => reference.SessionId == "child-live"), TimeSpan.FromSeconds(3));

        server.PushEvent("message.part.updated", new
        {
            sessionID = session.SessionId,
            part = new
            {
                id = "part-task-live",
                messageID = "msg-task",
                type = "tool",
                callID = "call-task-live",
                tool = "task",
                state = new
                {
                    status = "running",
                    title = "Running subagent",
                },
            },
        });

        await WaitUntilAsync(
            () => session.Messages.Any(message => message.Parts.OfType<OpenCodeToolMessagePart>().Any(part => part.CallId == "call-task-live")),
            TimeSpan.FromSeconds(3));

        Assert.Empty(session.ChildTaskLifecycles);
    }

    [Fact]
    public async Task RunningTaskToolWithoutMetadataBindsExactOriginChildReference()
    {
        using var server = new FakeOpenCodeServer();
        server.SetChildrenPayload(new object[]
        {
            new
            {
                id = "child-live",
                parentSessionId = server.SessionId,
                title = "Live child",
                metadata = new
                {
                    taskOrigin = new
                    {
                        parentSessionId = server.SessionId,
                        sourceMessageId = "msg-task",
                        toolCallId = "call-task-live",
                        childSessionId = "child-live",
                        agent = "general",
                    },
                },
            },
        });
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-user", "spawn a subagent"),
            server.CreateAssistantMessage("msg-task", string.Empty, "msg-user"),
        ]);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => session.Capabilities.ChildSessions.Any(reference => reference.SessionId == "child-live"), TimeSpan.FromSeconds(3));

        server.PushEvent("message.part.updated", new
        {
            sessionID = session.SessionId,
            part = new
            {
                id = "part-task-live",
                messageID = "msg-task",
                type = "tool",
                callID = "call-task-live",
                tool = "task",
                state = new
                {
                    status = "running",
                    title = "Provider-only running subagent",
                    metadata = new
                    {
                        openai = new { itemId = "provider-row-live" },
                    },
                },
            },
        });

        await WaitUntilAsync(() => session.ChildTaskLifecycles.Count == 1, TimeSpan.FromSeconds(3));

        AssertTaskLifecycle(session.ChildTaskLifecycles, session.SessionId, "msg-task", "call-task-live", "child-live");
        AssertChildSessionReference(session.Capabilities.ChildSessions, session.SessionId, "msg-task", "call-task-live", "child-live");
    }

    [Fact]
    public async Task RunningTaskToolWithoutMetadataIgnoresSpeculativeTaskOriginAlias()
    {
        using var server = new FakeOpenCodeServer();
        server.SetChildrenPayload(new object[]
        {
            new
            {
                id = "child-alias",
                parentSessionId = server.SessionId,
                title = "Alias child",
                metadata = new
                {
                    task_origin = new
                    {
                        parentSessionId = server.SessionId,
                        sourceMessageId = "msg-task",
                        toolCallId = "call-task-alias",
                        childSessionId = "child-alias",
                    },
                },
            },
        });
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-user", "spawn a subagent"),
            server.CreateAssistantMessage("msg-task", string.Empty, "msg-user"),
        ]);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => session.Capabilities.ChildSessions.Any(reference => reference.SessionId == "child-alias"), TimeSpan.FromSeconds(3));

        server.PushEvent("message.part.updated", new
        {
            sessionID = session.SessionId,
            part = new
            {
                id = "part-task-alias",
                messageID = "msg-task",
                type = "tool",
                callID = "call-task-alias",
                tool = "task",
                state = new
                {
                    status = "running",
                    title = "Alias provider-only subagent",
                    metadata = new
                    {
                        openai = new { itemId = "provider-row-alias" },
                    },
                },
            },
        });

        await WaitUntilAsync(
            () => session.Messages.Any(message => message.Parts.OfType<OpenCodeToolMessagePart>().Any(part => part.CallId == "call-task-alias")),
            TimeSpan.FromSeconds(3));

        Assert.Empty(session.ChildTaskLifecycles);
        Assert.DoesNotContain(session.Capabilities.ChildSessions, reference => string.Equals(reference.SourceToolCallId, "call-task-alias", StringComparison.Ordinal));
    }

    [Fact(Skip = "Child lifecycle route reconciliation is supported and covered only by the managed-global topology.")]
    public async Task SessionDiffRefreshesMessagesWhenStateMetadataBindsTaskLifecycle()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-user", "spawn three subagents"),
            server.CreateAssistantMessage("msg-task", string.Empty, "msg-user"),
        ]);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => session.Messages.Any(message => message.Id == "msg-task"), TimeSpan.FromSeconds(3));
        Assert.Empty(session.ChildTaskLifecycles);

        var messageRequestsBeforeDiff = server.CountRequests($"/session/{session.SessionId}/message");
        server.SetChildrenPayload(new object[]
        {
            new { id = "child-live-1", parentSessionId = session.SessionId, title = "Child 1" },
            new { id = "child-live-2", parentSessionId = session.SessionId, title = "Child 2" },
            new { id = "child-live-3", parentSessionId = session.SessionId, title = "Child 3" },
        });
        server.SetMessages(session.SessionId,
        [
            server.CreateUserMessage("msg-user", "spawn three subagents"),
            CreateAssistantMessageWithTaskParts("msg-task", "msg-user", 3),
        ]);

        server.PushEvent("session.diff", new { sessionID = session.SessionId });

        await WaitUntilAsync(
            () => session.Capabilities.ChildSessions.Count(reference => reference.SessionId.StartsWith("child-live-", StringComparison.Ordinal)) == 3
                && session.ChildTaskLifecycles.Count == 3,
            TimeSpan.FromSeconds(3));

        Assert.True(server.CountRequests($"/session/{session.SessionId}/message") > messageRequestsBeforeDiff);
        Assert.Equal(
            ["child-live-1", "child-live-2", "child-live-3"],
            session.ChildTaskLifecycles.Select(item => item.ChildSession.SessionId).OrderBy(static id => id).ToArray());
        Assert.All(session.ChildTaskLifecycles, lifecycle =>
        {
            Assert.Equal(session.SessionId, lifecycle.ParentSessionId);
            Assert.Equal("msg-task", lifecycle.SourceMessageId);
            Assert.Equal(OpenCodeToolStatus.Running, lifecycle.Status);
            Assert.StartsWith("call-task-", lifecycle.ToolCallId, StringComparison.Ordinal);
        });
    }

    [Fact(Skip = "Child lifecycle route reconciliation is supported and covered only by the managed-global topology.")]
    public async Task RouteRefreshTaskMetadataAdoptsChildIdsForPendingProviderOnlyLiveTaskParts()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-user", "spawn two subagents"),
            server.CreateAssistantMessage("msg-task", string.Empty, "msg-user"),
        ]);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => session.Messages.Any(message => message.Id == "msg-task"), TimeSpan.FromSeconds(3));

        server.PushEvent("message.part.updated", new
        {
            sessionID = session.SessionId,
            part = new
            {
                id = "part-task-lower",
                messageID = "msg-task",
                type = "tool",
                callID = "call-task-lower",
                tool = "task",
                state = new
                {
                    status = "running",
                    title = "Provider-only subagent lower",
                    metadata = new
                    {
                        openai = new { itemId = "provider-row-lower" },
                    },
                },
            },
        });
        server.PushEvent("message.part.updated", new
        {
            sessionID = session.SessionId,
            part = new
            {
                id = "part-task-upper",
                messageID = "msg-task",
                type = "tool",
                callID = "call-task-upper",
                tool = "task",
                state = new
                {
                    status = "running",
                    title = "Provider-only subagent upper",
                    input = new
                    {
                        task_id = "child-upper",
                    },
                    metadata = new
                    {
                        openai = new { itemId = "provider-row-upper" },
                    },
                },
            },
        });
        await WaitUntilAsync(
            () => session.Messages.SelectMany(message => message.Parts.OfType<OpenCodeToolMessagePart>()).Count(part => part.ToolName == "task") == 2,
            TimeSpan.FromSeconds(3));
        Assert.Empty(session.ChildTaskLifecycles);
        Assert.Contains(
            session.ExportTaskMetadataTransitions(50),
            transition => transition.Source == "sse.message.part.updated"
                && transition.ToolCallId == "call-task-lower"
                && transition.StateMetadataPresent
                && !transition.StateMetadataChildSessionPresent
                && !transition.AuthoritativeChildSessionPresent
                && transition.TerminalReason == "task-metadata.present-without-authoritative-child");

        var messageRequestsBeforeDiff = server.CountRequests($"/session/{session.SessionId}/message");
        server.SetChildrenPayload(new object[]
        {
            new { id = "child-lower", parentSessionId = session.SessionId, title = "Child lower route row" },
            new
            {
                id = "child-upper",
                parentSessionId = session.SessionId,
                title = "Child upper route row",
                metadata = new
                {
                    taskOrigin = new
                    {
                        parentSessionId = session.SessionId,
                        sourceMessageId = "msg-task",
                        toolCallId = "call-task-upper",
                        childSessionId = "child-upper",
                        childTurnMessageId = "child-turn-upper",
                        agent = "general",
                        background = false,
                    },
                },
            },
        });
        server.SetMessages(session.SessionId,
        [
            server.CreateUserMessage("msg-user", "spawn two subagents"),
            CreateAssistantMessageWithMixedTaskMetadataParts("msg-task", "msg-user", session.SessionId),
        ]);

        server.PushEvent("session.diff", new { sessionID = session.SessionId });

        await WaitUntilAsync(
            () => session.ChildTaskLifecycles.Any(lifecycle => lifecycle.ChildSession.SessionId == "child-lower")
                && session.ChildTaskLifecycles.Any(lifecycle => lifecycle.ChildSession.SessionId == "child-upper"),
            TimeSpan.FromSeconds(3));

        Assert.True(server.CountRequests($"/session/{session.SessionId}/message") > messageRequestsBeforeDiff);
        AssertTaskLifecycle(session.ChildTaskLifecycles, session.SessionId, "msg-task", "call-task-lower", "child-lower");
        AssertTaskLifecycle(session.ChildTaskLifecycles, session.SessionId, "msg-task", "call-task-upper", "child-upper");
        var exactSupplied = Assert.Single(session.ChildTaskLifecycles, lifecycle => lifecycle.ToolCallId == "call-task-upper");
        Assert.Equal(OpenCodeTaskBindingAuthority.ExactLiveOrigin, exactSupplied.Authority);
        Assert.Equal(OpenCodeTaskInputClassification.Supplied, exactSupplied.InputClassification);
        Assert.True((bool)typeof(OpenCodeChildTaskLifecycle)
            .GetProperty("InvocationActivityAuthorized", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(exactSupplied)!);
        Assert.Equal(
            "child-turn-upper",
            typeof(OpenCodeChildTaskLifecycle)
                .GetProperty("ChildTurnMessageId", BindingFlags.Instance | BindingFlags.NonPublic)!
                .GetValue(exactSupplied));
        AssertChildSessionReference(session.Capabilities.ChildSessions, session.SessionId, "msg-task", "call-task-lower", "child-lower");
        AssertChildSessionReference(session.Capabilities.ChildSessions, session.SessionId, "msg-task", "call-task-upper", "child-upper");
    }

    [Theory]
    [InlineData("{\"sessionID\":\"child\",\"sessionID\":\"other\"}")]
    [InlineData("{\"sessionID\":\"other\",\"sessionID\":\"child\"}")]
    [InlineData("{\"sessionID\":\"child\",\"sessionId\":\"other\"}")]
    [InlineData("{\"sessionId\":\"other\",\"sessionID\":\"child\"}")]
    [InlineData("{\"sessionID\":42}")]
    public void EventSessionAuthorityRejectsDuplicateAliasAndNonStringValues(string json)
    {
        using var document = JsonDocument.Parse(json);
        var method = typeof(OpenCodeRuntimeSession).GetMethod(
            "GetPreferredEventSessionId",
            BindingFlags.Static | BindingFlags.NonPublic)!;

        var sessionId = method.Invoke(null, [document.RootElement]);

        Assert.Null(sessionId);
    }

    [Fact(Skip = "Child lifecycle route reconciliation is supported and covered only by the managed-global topology.")]
    public async Task ProviderOnlyLiveTaskPartQueuesBoundedRouteMetadataRepairWhileRunning()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-user", "spawn one subagent"),
            server.CreateAssistantMessage("msg-task", string.Empty, "msg-user"),
        ]);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => session.Messages.Any(message => message.Id == "msg-task"), TimeSpan.FromSeconds(3));

        server.SetChildrenPayload(new object[]
        {
            new { id = "child-lower", parentSessionId = session.SessionId, title = "Child lower route row" },
        });
        server.SetMessages(session.SessionId,
        [
            server.CreateUserMessage("msg-user", "spawn one subagent"),
            CreateAssistantMessageWithMixedTaskMetadataParts("msg-task", "msg-user", session.SessionId),
        ]);
        var windowRequestsBeforeTaskPart = server.CountRequests($"/session/{session.SessionId}/transcript_window");

        server.PushEventWithoutTranscriptProjection("message.part.updated", new
        {
            sessionID = session.SessionId,
            part = new
            {
                id = "part-task-lower",
                messageID = "msg-task",
                type = "tool",
                callID = "call-task-lower",
                tool = "task",
                state = new
                {
                    status = "running",
                    title = "Provider-only subagent lower",
                    metadata = new
                    {
                        openai = new { itemId = "provider-row-lower" },
                    },
                },
            },
        });

        await WaitUntilAsync(
            () => session.ChildTaskLifecycles.Any(lifecycle => lifecycle.ChildSession.SessionId == "child-lower"),
            TimeSpan.FromSeconds(3));

        Assert.True(server.CountRequests($"/session/{session.SessionId}/transcript_window") > windowRequestsBeforeTaskPart);
        AssertTaskLifecycle(session.ChildTaskLifecycles, session.SessionId, "msg-task", "call-task-lower", "child-lower");
        Assert.Contains(
            session.ExportTaskMetadataTransitions(100),
            transition => transition.Source == "refresh.merge"
                && transition.Action == "route-metadata-adopted"
                && transition.ToolCallId == "call-task-lower"
                && transition.AuthoritativeChildSessionPresent
                && transition.ChildSessionId is not null
                && transition.ChildSessionId.StartsWith("childSession:", StringComparison.Ordinal)
                && !transition.ChildSessionId.Contains("child-lower", StringComparison.Ordinal));
    }

    [Fact(Skip = "Child lifecycle route reconciliation is supported and covered only by the managed-global topology.")]
    public async Task RouteRefreshTaskMetadataAdoptsChildIdWithoutDiscardingPendingLiveTerminalTaskState()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-user", "spawn a subagent"),
            server.CreateAssistantMessage("msg-task", string.Empty, "msg-user"),
        ]);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => session.Messages.Any(message => message.Id == "msg-task"), TimeSpan.FromSeconds(3));

        server.PushEvent("message.part.updated", new
        {
            sessionID = session.SessionId,
            part = new
            {
                id = "part-task-terminal",
                messageID = "msg-task",
                type = "tool",
                callID = "call-task-terminal",
                tool = "task",
                state = new
                {
                    status = "error",
                    title = "Live terminal subagent",
                    input = new { prompt = "live terminal prompt" },
                    output = "Live terminal output",
                    error = "Live terminal error",
                    metadata = new
                    {
                        openai = new { itemId = "provider-row-terminal" },
                    },
                },
            },
        });
        await WaitUntilAsync(
            () => session.Messages.SelectMany(message => message.Parts.OfType<OpenCodeToolMessagePart>())
                .Any(part => part.CallId == "call-task-terminal" && part.Status == OpenCodeToolStatus.Error),
            TimeSpan.FromSeconds(3));
        Assert.Empty(session.ChildTaskLifecycles);

        var messageRequestsBeforeDiff = server.CountRequests($"/session/{session.SessionId}/message");
        server.SetChildrenPayload(new object[]
        {
            new { id = "child-terminal", parentSessionId = session.SessionId, title = "Child terminal route row" },
        });
        server.SetMessages(session.SessionId,
        [
            server.CreateUserMessage("msg-user", "spawn a subagent"),
            CreateAssistantMessageWithTerminalRouteTaskMetadata("msg-task", "msg-user", session.SessionId),
        ]);

        server.PushEvent("session.diff", new { sessionID = session.SessionId });

        await WaitUntilAsync(
            () => session.ChildTaskLifecycles.Any(lifecycle => lifecycle.ChildSession.SessionId == "child-terminal"),
            TimeSpan.FromSeconds(3));

        Assert.True(server.CountRequests($"/session/{session.SessionId}/message") > messageRequestsBeforeDiff);
        var lifecycle = Assert.Single(session.ChildTaskLifecycles.Where(item => item.ChildSession.SessionId == "child-terminal"));
        Assert.Equal(session.SessionId, lifecycle.ParentSessionId);
        Assert.Equal("msg-task", lifecycle.SourceMessageId);
        Assert.Equal("call-task-terminal", lifecycle.ToolCallId);
        Assert.Equal(OpenCodeToolStatus.Error, lifecycle.Status);
        AssertChildSessionReference(session.Capabilities.ChildSessions, session.SessionId, "msg-task", "call-task-terminal", "child-terminal");

        var tool = Assert.Single(session.Messages.SelectMany(message => message.Parts.OfType<OpenCodeToolMessagePart>()).Where(part => part.CallId == "call-task-terminal"));
        Assert.Equal(OpenCodeToolStatus.Error, tool.Status);
        Assert.Equal("Live terminal subagent", tool.Title);
        Assert.Equal("Live terminal output", tool.Summary);
        Assert.Equal("Live terminal error", tool.ErrorText);
        Assert.Contains("live terminal prompt", tool.Input, StringComparison.Ordinal);
        Assert.True(tool.Details.TryGetValue("metadata", out var metadata));
        Assert.Contains("child-terminal", metadata, StringComparison.Ordinal);
    }

    [Fact(Skip = "Child lifecycle route reconciliation is supported and covered only by the managed-global topology.")]
    public async Task RouteRefreshMismatchedOrSelfTaskMetadataDoesNotClearPendingLiveTaskStateOrCreateLifecycle()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-user", "spawn two subagents"),
            server.CreateAssistantMessage("msg-task", string.Empty, "msg-user"),
        ]);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => session.Messages.Any(message => message.Id == "msg-task"), TimeSpan.FromSeconds(3));

        server.PushEvent("message.part.updated", new
        {
            sessionID = session.SessionId,
            part = new
            {
                id = "part-task-mismatch",
                messageID = "msg-task",
                type = "tool",
                callID = "call-task-mismatch",
                tool = "task",
                state = new
                {
                    status = "completed",
                    title = "Live mismatch terminal",
                    output = "Live mismatch output",
                    metadata = new
                    {
                        openai = new { itemId = "provider-row-mismatch" },
                    },
                },
            },
        });
        server.PushEvent("message.part.updated", new
        {
            sessionID = session.SessionId,
            part = new
            {
                id = "part-task-self",
                messageID = "msg-task",
                type = "tool",
                callID = "call-task-self",
                tool = "task",
                state = new
                {
                    status = "completed",
                    title = "Live self terminal",
                    output = "Live self output",
                    metadata = new
                    {
                        openai = new { itemId = "provider-row-self" },
                    },
                },
            },
        });
        await WaitUntilAsync(
            () => session.Messages.SelectMany(message => message.Parts.OfType<OpenCodeToolMessagePart>()).Count(part => part.Status == OpenCodeToolStatus.Completed) == 2,
            TimeSpan.FromSeconds(3));
        Assert.Empty(session.ChildTaskLifecycles);

        var messageRequestsBeforeDiff = server.CountRequests($"/session/{session.SessionId}/message");
        server.SetMessages(session.SessionId,
        [
            server.CreateUserMessage("msg-user", "spawn two subagents"),
            CreateAssistantMessageWithUnsafeRouteTaskMetadata("msg-task", "msg-user", session.SessionId),
            server.CreateAssistantMessage("msg-route-marker", "route refresh applied", "msg-task"),
        ]);

        server.PushEvent("session.diff", new { sessionID = session.SessionId });

        await WaitUntilAsync(
            () => server.CountRequests($"/session/{session.SessionId}/message") > messageRequestsBeforeDiff
                && session.Messages.Any(message => message.Id == "msg-route-marker"),
            TimeSpan.FromSeconds(3));

        Assert.Empty(session.ChildTaskLifecycles);
        Assert.DoesNotContain(session.Capabilities.ChildSessions, reference => string.Equals(reference.SessionId, "child-mismatch", StringComparison.Ordinal));
        Assert.DoesNotContain(session.Capabilities.ChildSessions, reference => string.Equals(reference.SessionId, session.SessionId, StringComparison.Ordinal));
        Assert.Contains(
            session.ExportTaskMetadataTransitions(100),
            transition => transition.ToolCallId == "call-task-mismatch"
                && transition.StateMetadataPresent
                && !transition.AuthoritativeChildSessionPresent
                && transition.TerminalReason == "task-metadata.present-without-authoritative-child");

        var toolParts = session.Messages.SelectMany(message => message.Parts.OfType<OpenCodeToolMessagePart>()).ToArray();
        var mismatchTool = Assert.Single(toolParts.Where(part => part.CallId == "call-task-mismatch"));
        Assert.Equal(OpenCodeToolStatus.Completed, mismatchTool.Status);
        Assert.Equal("Live mismatch terminal", mismatchTool.Title);
        Assert.Equal("Live mismatch output", mismatchTool.Summary);
        var selfTool = Assert.Single(toolParts.Where(part => part.CallId == "call-task-self"));
        Assert.Equal(OpenCodeToolStatus.Completed, selfTool.Status);
        Assert.Equal("Live self terminal", selfTool.Title);
        Assert.Equal("Live self output", selfTool.Summary);
    }

    [Fact]
    public async Task RunningTaskToolWithoutMetadataWithMultipleChildReferencesForSameTaskCallFailsClosed()
    {
        using var server = new FakeOpenCodeServer();
        server.SetChildrenPayload(new object[]
        {
            new
            {
                id = "child-one",
                parentSessionId = server.SessionId,
                title = "Child one",
                metadata = new
                {
                    taskOrigin = new
                    {
                        parentSessionId = server.SessionId,
                        sourceMessageId = "msg-task",
                        toolCallId = "call-task-live",
                        childSessionId = "child-one",
                        agent = "general",
                    },
                },
            },
            new
            {
                id = "child-two",
                parentSessionId = server.SessionId,
                title = "Child two",
                metadata = new
                {
                    taskOrigin = new
                    {
                        parentSessionId = server.SessionId,
                        sourceMessageId = "msg-task",
                        toolCallId = "call-task-live",
                        childSessionId = "child-two",
                        agent = "general",
                    },
                },
            },
        });
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-user", "spawn a subagent"),
            server.CreateAssistantMessage("msg-task", string.Empty, "msg-user"),
        ]);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => session.Capabilities.ChildSessions.Count(reference => reference.SourceToolCallId == "call-task-live") == 2, TimeSpan.FromSeconds(3));

        server.PushEvent("message.part.updated", new
        {
            sessionID = session.SessionId,
            part = new
            {
                id = "part-task-live",
                messageID = "msg-task",
                type = "tool",
                callID = "call-task-live",
                tool = "task",
                state = new
                {
                    status = "running",
                    title = "Running subagent",
                },
            },
        });

        await WaitUntilAsync(
            () => session.Messages.Any(message => message.Parts.OfType<OpenCodeToolMessagePart>().Any(part => part.CallId == "call-task-live")),
            TimeSpan.FromSeconds(3));

        Assert.Empty(session.ChildTaskLifecycles);
    }

    [Fact]
    public async Task BackgroundTaskMetadataBlocksLifecycleInferenceFromChildReference()
    {
        using var server = new FakeOpenCodeServer();
        server.SetChildrenPayload(new object[]
        {
            new
            {
                id = "child-background",
                parentSessionId = server.SessionId,
                metadata = new
                {
                    taskOrigin = new
                    {
                        parentSessionId = server.SessionId,
                        sourceMessageId = "msg-task",
                        toolCallId = "call-task-background",
                        childSessionId = "child-background",
                        background = true,
                    },
                },
            },
        });
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-user", "spawn a subagent"),
            server.CreateAssistantMessage("msg-task", string.Empty, "msg-user"),
        ]);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => session.Capabilities.ChildSessions.Any(reference => reference.SessionId == "child-background"), TimeSpan.FromSeconds(3));

        server.PushEvent("message.part.updated", new
        {
            sessionID = session.SessionId,
            part = new
            {
                id = "part-task-background",
                messageID = "msg-task",
                type = "tool",
                callID = "call-task-background",
                tool = "task",
                state = new
                {
                    status = "running",
                    title = "Background subagent",
                },
                metadata = new
                {
                    background = true,
                },
            },
        });

        await WaitUntilAsync(
            () => session.Messages.Any(message => message.Parts.OfType<OpenCodeToolMessagePart>().Any(part => part.CallId == "call-task-background")),
            TimeSpan.FromSeconds(3));

        Assert.Empty(session.ChildTaskLifecycles);
    }

    [Fact]
    public async Task RunningTaskToolMetadataUpdatesExistingChildSessionReferenceWithRicherFields()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-user", "spawn a subagent"),
            server.CreateAssistantMessage("msg-task", string.Empty, "msg-user"),
        ]);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => session.Messages.Any(message => message.Id == "msg-task"), TimeSpan.FromSeconds(3));

        server.PushEvent("message.part.updated", new
        {
            sessionID = session.SessionId,
            part = new
            {
                id = "part-task-live",
                messageID = "msg-task",
                type = "tool",
                callID = "call-task-live",
                tool = "task",
                state = new
                {
                    status = "running",
                    title = "Running subagent",
                },
                metadata = new
                {
                    sessionId = "child-live",
                    parentSessionId = session.SessionId,
                },
            },
        });
        await WaitUntilAsync(
            () => session.Capabilities.ChildSessions.Any(reference => string.Equals(reference.SessionId, "child-live", StringComparison.Ordinal)),
            TimeSpan.FromSeconds(3));
        Assert.Null(session.Capabilities.ChildSessions.Single(reference => string.Equals(reference.SessionId, "child-live", StringComparison.Ordinal)).Title);

        server.PushEvent("message.part.updated", new
        {
            sessionID = session.SessionId,
            part = new
            {
                id = "part-task-live",
                messageID = "msg-task",
                type = "tool",
                callID = "call-task-live",
                tool = "task",
                state = new
                {
                    status = "running",
                    title = "Running subagent",
                },
                metadata = new
                {
                    sessionId = "child-live",
                    parentSessionId = session.SessionId,
                    title = "Richer live child",
                    agent = "build",
                    model = new
                    {
                        providerID = "opencode",
                        modelID = "gpt-5.5",
                    },
                },
            },
        });

        await WaitUntilAsync(
            () => session.Capabilities.ChildSessions.Any(reference => string.Equals(reference.SessionId, "child-live", StringComparison.Ordinal)
                && string.Equals(reference.Title, "Richer live child", StringComparison.Ordinal)),
            TimeSpan.FromSeconds(3));

        var child = Assert.Single(session.Capabilities.ChildSessions.Where(reference => string.Equals(reference.SessionId, "child-live", StringComparison.Ordinal)));
        Assert.Equal("Richer live child", child.Title);
        Assert.Equal("build", child.Agent);
        Assert.Equal("opencode", child.Model?.ProviderId);
        Assert.Equal("gpt-5.5", child.Model?.ModelId);
    }

    [Fact]
    public async Task ChildRowsEnrichStateMetadataBoundChildWithoutOverwritingSourceTuple()
    {
        using var server = new FakeOpenCodeServer();
        server.SetChildrenPayload(new object[]
        {
            new
            {
                id = "child-live",
                parentSessionId = server.SessionId,
                title = "Child row title",
                agent = "explore",
                model = new
                {
                    providerID = "opencode",
                    modelID = "gpt-5.5",
                },
            },
        });
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-user", "spawn a subagent"),
            server.CreateAssistantMessage("msg-task", string.Empty, "msg-user"),
        ]);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => session.Capabilities.ChildSessions.Any(reference => reference.SessionId == "child-live"), TimeSpan.FromSeconds(3));

        server.PushEvent("message.part.updated", new
        {
            sessionID = session.SessionId,
            part = new
            {
                id = "part-task-live",
                messageID = "msg-task",
                type = "tool",
                callID = "call-task-live",
                tool = "task",
                state = new
                {
                    status = "running",
                    title = "Running subagent",
                    metadata = new
                    {
                        sessionId = "child-live",
                    },
                },
            },
        });

        await WaitUntilAsync(() => session.ChildTaskLifecycles.Count == 1, TimeSpan.FromSeconds(3));
        var lifecycle = Assert.Single(session.ChildTaskLifecycles);
        Assert.Equal("Child row title", lifecycle.ChildSession.Title);
        Assert.Equal("explore", lifecycle.ChildSession.Agent);
        Assert.Equal("opencode", lifecycle.ChildSession.Model?.ProviderId);
        Assert.Equal("gpt-5.5", lifecycle.ChildSession.Model?.ModelId);
        Assert.Equal("msg-task", lifecycle.ChildSession.SourceMessageId);
        Assert.Equal("call-task-live", lifecycle.ChildSession.SourceToolCallId);

        await WaitUntilAsync(
            () => session.Capabilities.ChildSessions.Any(child => child.SessionId == "child-live"
                && child.SourceMessageId == "msg-task"
                && child.SourceToolCallId == "call-task-live"),
            TimeSpan.FromSeconds(3));

        var reference = Assert.Single(session.Capabilities.ChildSessions.Where(child => child.SessionId == "child-live"));
        Assert.Equal("Child row title", reference.Title);
        Assert.Equal("explore", reference.Agent);
        Assert.Equal("opencode", reference.Model?.ProviderId);
        Assert.Equal("gpt-5.5", reference.Model?.ModelId);
        Assert.Equal("msg-task", reference.SourceMessageId);
        Assert.Equal("call-task-live", reference.SourceToolCallId);
    }

    [Fact]
    public async Task RunningTaskToolMetadataWithMismatchedParentFailsClosed()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-user", "spawn a subagent"),
            server.CreateAssistantMessage("msg-task", string.Empty, "msg-user"),
        ]);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => session.Messages.Any(message => message.Id == "msg-task"), TimeSpan.FromSeconds(3));

        server.PushEvent("message.part.updated", new
        {
            sessionID = session.SessionId,
            part = new
            {
                id = "part-task-mismatch",
                messageID = "msg-task",
                type = "tool",
                callID = "call-task-mismatch",
                tool = "task",
                state = new
                {
                    status = "running",
                    title = "Running subagent",
                    metadata = new
                    {
                        sessionId = "child-mismatch",
                        parentSessionId = "ses-other-parent",
                    },
                },
            },
        });

        await WaitUntilAsync(
            () => session.Messages.Any(message => message.Parts.OfType<OpenCodeToolMessagePart>().Any(part => string.Equals(part.CallId, "call-task-mismatch", StringComparison.Ordinal))),
            TimeSpan.FromSeconds(3));

        Assert.DoesNotContain(session.Capabilities.ChildSessions, reference => string.Equals(reference.SessionId, "child-mismatch", StringComparison.Ordinal));
    }

    [Fact]
    public async Task RunningTaskToolMetadataMalformedPayloadFailsClosed()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-user", "spawn a subagent"),
            server.CreateAssistantMessage("msg-task", string.Empty, "msg-user"),
        ]);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => session.Messages.Any(message => message.Id == "msg-task"), TimeSpan.FromSeconds(3));

        server.PushEvent("message.part.updated", new
        {
            sessionID = session.SessionId,
            part = new
            {
                id = "part-task-malformed",
                messageID = "msg-task",
                type = "tool",
                callID = "call-task-malformed",
                tool = "task",
                state = new
                {
                    status = "running",
                    title = "Running subagent",
                },
                metadata = "not-json-object",
            },
        });

        await WaitUntilAsync(
            () => session.Messages.Any(message => message.Parts.OfType<OpenCodeToolMessagePart>().Any(part => string.Equals(part.CallId, "call-task-malformed", StringComparison.Ordinal))),
            TimeSpan.FromSeconds(3));

        Assert.DoesNotContain(session.Capabilities.ChildSessions, reference => string.Equals(reference.SessionId, "child-malformed", StringComparison.Ordinal));
        Assert.Empty(session.Capabilities.ChildSessions);
    }

    [Fact]
    public async Task TaskToolStateMetadataBackgroundAndSelfParentFactsFailClosed()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-user", "spawn a subagent"),
            server.CreateAssistantMessage("msg-task", string.Empty, "msg-user"),
        ]);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => session.Messages.Any(message => message.Id == "msg-task"), TimeSpan.FromSeconds(3));

        server.PushEvent("message.part.updated", new
        {
            sessionID = session.SessionId,
            part = new
            {
                id = "part-task-background",
                messageID = "msg-task",
                type = "tool",
                callID = "call-task-background",
                tool = "task",
                state = new
                {
                    status = "running",
                    title = "Background subagent",
                    metadata = new
                    {
                        sessionId = "child-background",
                        parentSessionId = session.SessionId,
                        background = true,
                    },
                },
            },
        });
        server.PushEvent("message.part.updated", new
        {
            sessionID = session.SessionId,
            part = new
            {
                id = "part-task-ambiguous",
                messageID = "msg-task",
                type = "tool",
                callID = "call-task-ambiguous",
                tool = "task",
                state = new
                {
                    status = "running",
                    title = "Self-parent subagent",
                    metadata = new
                    {
                        sessionId = session.SessionId,
                    },
                },
            },
        });

        await WaitUntilAsync(
            () => session.Messages.Any(message => message.Parts.OfType<OpenCodeToolMessagePart>().Any(part => string.Equals(part.CallId, "call-task-background", StringComparison.Ordinal)))
                && session.Messages.Any(message => message.Parts.OfType<OpenCodeToolMessagePart>().Any(part => string.Equals(part.CallId, "call-task-ambiguous", StringComparison.Ordinal))),
            TimeSpan.FromSeconds(3));

        Assert.DoesNotContain(session.Capabilities.ChildSessions, reference => string.Equals(reference.SessionId, "child-background", StringComparison.Ordinal));
        Assert.DoesNotContain(session.Capabilities.ChildSessions, reference => string.Equals(reference.SessionId, session.SessionId, StringComparison.Ordinal));
        Assert.Empty(session.ChildTaskLifecycles);
    }

    [Fact]
    public async Task MalformedLiveDeltaTerminalizesWithoutRepairReads()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-user", "stream"),
            server.CreateAssistantMessage("msg-stream", string.Empty, "msg-user"),
        ]);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => server.CountRequests("/session/status") >= 1, TimeSpan.FromSeconds(3));
        await WaitUntilAsync(() => session.Messages.Any(message => message.Id == "msg-stream"), TimeSpan.FromSeconds(3));

        var messageRequests = server.CountRequests($"/session/{session.SessionId}/message");
        var statusRequests = server.CountRequests("/session/status");
        var turnsRequests = server.CountRequests($"/session/{session.SessionId}/turns");
        var childrenRequests = server.CountRequests($"/session/{session.SessionId}/children");
        var sessionInfoRequests = server.CountRequests($"/session/{session.SessionId}");
        var todoRequests = server.CountRequests($"/session/{session.SessionId}/todo");

        server.PushEvent("message.part.delta", new
        {
            sessionID = session.SessionId,
            messageID = "msg-stream",
            partID = "missing-part",
            field = "text",
            delta = "raw repair trigger",
        });

        await WaitUntilAsync(() => session.State == OpenCodeSessionState.Faulted, TimeSpan.FromSeconds(3));

        Assert.Contains("message.part.delta", session.LastError, StringComparison.Ordinal);
        Assert.Equal(messageRequests, server.CountRequests($"/session/{session.SessionId}/message"));
        Assert.Equal(statusRequests, server.CountRequests("/session/status"));
        Assert.Equal(todoRequests, server.CountRequests($"/session/{session.SessionId}/todo"));
        Assert.Equal(turnsRequests, server.CountRequests($"/session/{session.SessionId}/turns"));
        Assert.Equal(childrenRequests, server.CountRequests($"/session/{session.SessionId}/children"));
        Assert.Equal(sessionInfoRequests, server.CountRequests($"/session/{session.SessionId}"));
    }

    [Theory]
    [InlineData("agent")]
    [InlineData("patch")]
    [InlineData("retry")]
    [InlineData("snapshot")]
    [InlineData("step-start")]
    public async Task ProtocolOnlyLivePartIsExplicitNoOp(string partType)
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-user", "stream"),
            server.CreateAssistantMessage("msg-stream", string.Empty, "msg-user"),
        ]);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => session.Messages.Any(message => message.Id == "msg-stream"), TimeSpan.FromSeconds(3));

        var messageRequests = server.CountRequests($"/session/{session.SessionId}/message");
        server.PushEvent("message.part.updated", new
        {
            sessionID = session.SessionId,
            part = new
            {
                id = $"part-{partType}",
                messageID = "msg-stream",
                type = partType,
            },
        });

        await Task.Delay(100);

        Assert.NotEqual(OpenCodeSessionState.Faulted, session.State);
        Assert.Null(session.LastError);
        Assert.Equal(messageRequests, server.CountRequests($"/session/{session.SessionId}/message"));
    }

    [Fact]
    public async Task BusyStatusAppliesDirectlyWithoutRepairReads()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId, [server.CreateUserMessage("msg-user", "work")]);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => server.CountRequests("/session/status") >= 1, TimeSpan.FromSeconds(3));

        var todoRequests = server.CountRequests($"/session/{session.SessionId}/todo");
        var messageRequests = server.CountRequests($"/session/{session.SessionId}/message");
        server.PushEvent("session.status", new { sessionID = session.SessionId, status = new { type = "busy" } });

        await WaitUntilAsync(
            () => session.State == OpenCodeSessionState.Running,
            TimeSpan.FromSeconds(3));

        Assert.Equal(messageRequests, server.CountRequests($"/session/{session.SessionId}/message"));
        Assert.Equal(todoRequests, server.CountRequests($"/session/{session.SessionId}/todo"));
    }

    [Fact]
    public async Task OperatorReplyWaitsForAuthoritativeStatusAndTranscriptEvents()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        server.SetPermissions(session.SessionId, [server.CreateApproval("perm-watchdog", "edit", "call-1", "msg-1")]);
        server.PushEvent("permission.asked", new { sessionID = session.SessionId });

        await WaitUntilAsync(
            () => session.State == OpenCodeSessionState.WaitingForApproval && session.PendingApproval is not null,
            TimeSpan.FromSeconds(3));

        var messageRequests = server.CountRequests($"/session/{session.SessionId}/message");
        server.SetStatus(session.SessionId, new { type = "busy" });
        server.SetMessages(session.SessionId, [server.CreateAssistantMessage("msg-after-approval", "after approval")]);

        await session.RespondToApprovalAsync(new OpenCodeApprovalDecision("perm-watchdog", OpenCodeApprovalReply.Once));

        Assert.Equal(messageRequests, server.CountRequests($"/session/{session.SessionId}/message"));
        server.PushCurrentStatusEvent(session.SessionId);
        server.PushEvent("message.updated", new { sessionID = session.SessionId });

        await WaitUntilAsync(
            () => session.Messages.Any(message => message.Id == "msg-after-approval"),
            TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task ParentSessionSurfacesSafeChildApprovalAndRepliesToChildRequest()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var childSessionId = "ses-child-approval";
        server.SetMessages(session.SessionId, [server.CreateTaskMessage("msg-task-approval", "call-child-approval", childSessionId, session.SessionId)]);
        server.SetExactTaskChildSessions(("msg-task-approval", "call-child-approval", childSessionId, session.SessionId));
        server.SetPermissions(childSessionId, [server.CreateApproval("perm-child", "edit", sessionId: childSessionId)]);

        await InvokeRefreshAllAsync(
            session,
            OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.Approval | OpenCodeSessionChangeKind.Question,
            CancellationToken.None);

        var routed = Assert.IsAssignableFrom<IOpenCodeRoutedPendingInteractionSession>(session);
        Assert.Null(session.PendingApproval);
        var request = routed.RoutedPendingApproval;
        Assert.NotNull(request);
        Assert.Equal(childSessionId, request.SessionId);

        await routed.RespondToRoutedApprovalAsync(request!, new OpenCodeApprovalDecision("perm-child", OpenCodeApprovalReply.Once));

        Assert.Equal(1, server.PermissionReplyCount);
        await WaitUntilAsync(() => routed.RoutedPendingApproval is null, TimeSpan.FromSeconds(3));
    }

    [Fact]
    public async Task RoutedPendingApprovalSelectsUniqueRequestsForSafeChildSessionWithMultipleRows()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var childSessionId = "ses-child-multiple-approvals";
        server.SetMessages(session.SessionId, [server.CreateTaskMessage("msg-task-multiple-approvals", "call-child-multiple-approvals", childSessionId, session.SessionId)]);
        server.SetExactTaskChildSessions(("msg-task-multiple-approvals", "call-child-multiple-approvals", childSessionId, session.SessionId));
        server.SetPermissions(childSessionId,
        [
            server.CreateApproval("perm-child-first", "edit", "call-child-first", "msg-child-first", sessionId: childSessionId),
            server.CreateApproval("perm-child-first", "edit", "call-child-first-duplicate", "msg-child-first-duplicate", sessionId: childSessionId),
            server.CreateApproval("perm-child-second", "edit", "call-child-second", "msg-child-second", sessionId: childSessionId),
        ]);

        await InvokeRefreshAllAsync(
            session,
            OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.Approval,
            CancellationToken.None);

        var routed = Assert.IsAssignableFrom<IOpenCodeRoutedPendingInteractionSession>(session);
        var first = routed.RoutedPendingApproval;
        Assert.NotNull(first);
        Assert.Equal("perm-child-first", first.RequestId);
        var projection = session.ExportPermissionDebugProjection("perm-child-first", childSessionId);
        Assert.True(projection.PermissionRouteContainedTarget);
        Assert.True(projection.RoutedSelectedContainedTarget);
        Assert.Equal("applied", projection.LatestPermissionRouteApplyStatus);
        Assert.Equal(3, projection.TargetSessionRequestCount);
        Assert.Equal(2, projection.RoutedSelectedRequestCount);
        Assert.Contains(projection.TargetSessionRequestIdCounts, count => count.Id == "perm-child-first" && count.Count == 2);
        Assert.Contains(projection.DuplicateRequestIdCounts, count => count.Id == "perm-child-first" && count.Count == 2);
        Assert.Contains(projection.DuplicateSessionIdCounts, count => count.Id == childSessionId && count.Count == 3);
        Assert.Equal(1, projection.TargetSafeTask.SelectedSafeTaskCount);

        await routed.RespondToRoutedApprovalAsync(first!, new OpenCodeApprovalDecision("perm-child-first", OpenCodeApprovalReply.Once));

        Assert.Equal(1, server.PermissionReplyCount);
        Assert.Equal("perm-child-second", routed.RoutedPendingApproval?.RequestId);
    }

    [Fact]
    public async Task RoutedPendingApprovalAllowsChildPermissionToolAndMessageIdsToDifferFromParentTaskIds()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var childSessionId = "ses-child-mismatched-permission-origin";
        server.SetMessages(session.SessionId, [server.CreateTaskMessage("msg-parent-task-origin", "call-parent-task-origin", childSessionId, session.SessionId)]);
        server.SetExactTaskChildSessions(("msg-parent-task-origin", "call-parent-task-origin", childSessionId, session.SessionId));
        server.SetPermissions(childSessionId, [server.CreateApproval("perm-child-mismatched-origin", "edit", "call-child-internal-origin", "msg-child-internal-origin", sessionId: childSessionId)]);

        await InvokeRefreshAllAsync(
            session,
            OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.Approval,
            CancellationToken.None);

        var routed = Assert.IsAssignableFrom<IOpenCodeRoutedPendingInteractionSession>(session);
        Assert.Equal("perm-child-mismatched-origin", routed.RoutedPendingApproval?.RequestId);
        var projection = session.ExportPermissionDebugProjection("perm-child-mismatched-origin", childSessionId);
        Assert.True(projection.PermissionRouteContainedTarget);
        Assert.True(projection.RoutedSelectedContainedTarget);
        Assert.Empty(projection.TargetSafeTask.RejectionReasonCounts);
    }

    [Fact]
    public async Task RoutedPendingApprovalFailsClosedAndDiagnosesDuplicateActiveChildSessionTasks()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var childSessionId = "ses-child-duplicate-active";
        server.SetMessages(session.SessionId,
        [
            server.CreateTaskMessage("msg-task-duplicate-active-a", "call-child-duplicate-active-a", childSessionId, session.SessionId),
            server.CreateTaskMessage("msg-task-duplicate-active-b", "call-child-duplicate-active-b", childSessionId, session.SessionId),
        ]);
        server.SetExactTaskChildSessions(
            ("msg-task-duplicate-active-a", "call-child-duplicate-active-a", childSessionId, session.SessionId),
            ("msg-task-duplicate-active-b", "call-child-duplicate-active-b", childSessionId, session.SessionId));
        server.SetPermissions(childSessionId, [server.CreateApproval("perm-child-duplicate-active", "edit", "call-child-duplicate-active", "msg-child-duplicate-active", sessionId: childSessionId)]);

        await InvokeRefreshAllAsync(
            session,
            OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.Approval,
            CancellationToken.None);

        var routed = Assert.IsAssignableFrom<IOpenCodeRoutedPendingInteractionSession>(session);
        Assert.Null(routed.RoutedPendingApproval);
        var projection = session.ExportPermissionDebugProjection("perm-child-duplicate-active", childSessionId);
        Assert.True(projection.PermissionRouteContainedTarget);
        Assert.False(projection.RoutedSelectedContainedTarget);
        Assert.Equal(0, projection.TargetSafeTask.SafeCandidateCount);
        Assert.Equal(0, projection.TargetSafeTask.SelectedSafeTaskCount);
        Assert.Contains(projection.TargetSafeTask.RejectionReasonCounts, count => count.Id == "ambiguous-task-origin" && count.Count == 2);
    }

    [Fact]
    public async Task RoutedPendingPropertiesExposeOnlyChildPendingWhileActivePendingStaysDirect()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var childSessionId = "ses-child-routed-separate";
        server.SetMessages(session.SessionId, [server.CreateTaskMessage("msg-task-routed-separate", "call-child-routed-separate", childSessionId, session.SessionId)]);
        server.SetExactTaskChildSessions(("msg-task-routed-separate", "call-child-routed-separate", childSessionId, session.SessionId));
        server.SetPermissions(session.SessionId, [server.CreateApproval("perm-parent-direct", "edit", sessionId: session.SessionId)]);
        server.SetQuestions(childSessionId, [server.CreateSafeQuestion("question-child-routed-separate", childSessionId, "call-child-question", "msg-child-question")]);

        await InvokeRefreshAllAsync(
            session,
            OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.Approval | OpenCodeSessionChangeKind.Question,
            CancellationToken.None);

        var routed = Assert.IsAssignableFrom<IOpenCodeRoutedPendingInteractionSession>(session);
        Assert.Equal("perm-parent-direct", session.PendingApproval?.RequestId);
        Assert.Null(session.PendingQuestion);
        Assert.Null(routed.RoutedPendingApproval);
        Assert.Equal("question-child-routed-separate", routed.RoutedPendingQuestion?.RequestId);
    }

    [Fact]
    public async Task ParentSessionDoesNotRouteAmbiguousOrBackgroundChildApproval()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var childSessionId = "ses-child-ambiguous";
        server.SetMessages(session.SessionId, [server.CreateTaskMessage("msg-task-ambiguous", "call-child-ambiguous", childSessionId, session.SessionId, status: "completed")]);
        server.SetPermissions(childSessionId, [server.CreateApproval("perm-child-ambiguous", "edit", "call-child-ambiguous", "msg-task-ambiguous", sessionId: childSessionId)]);

        await InvokeRefreshAllAsync(
            session,
            OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.Approval,
            CancellationToken.None);

        var routed = Assert.IsAssignableFrom<IOpenCodeRoutedPendingInteractionSession>(session);
        Assert.Null(routed.RoutedPendingApproval);
        Assert.Null(session.PendingApproval);
    }

    [Fact]
    public async Task ParentSessionSurfacesSafeChildQuestionAndRepliesToChildRequest()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var childSessionId = "ses-child-question";
        server.SetMessages(session.SessionId, [server.CreateTaskMessage("msg-task-question", "call-child-question", childSessionId, session.SessionId)]);
        server.SetExactTaskChildSessions(("msg-task-question", "call-child-question", childSessionId, session.SessionId));
        server.SetQuestions(childSessionId, [server.CreateSafeQuestion("question-child", childSessionId, "call-child-internal-question", "msg-child-internal-question")]);

        await InvokeRefreshAllAsync(
            session,
            OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.Question,
            CancellationToken.None);

        var routed = Assert.IsAssignableFrom<IOpenCodeRoutedPendingInteractionSession>(session);
        Assert.Null(session.PendingQuestion);
        var request = routed.RoutedPendingQuestion;
        Assert.NotNull(request);
        Assert.Equal(childSessionId, request.SessionId);

        await routed.RespondToRoutedQuestionAsync(
            request!,
            new OpenCodeQuestionResponse("question-child", [["continue"]]));

        Assert.Equal(1, server.QuestionReplyCount);
        await WaitUntilAsync(() => routed.RoutedPendingQuestion is null, TimeSpan.FromSeconds(3));
    }

    [Fact]
    public async Task ApprovalHistoryAlwaysGrantAutoRepliesSafeChildApprovalAfterRestart()
    {
        var storageRoot = CreateTemporaryDirectory();
        try
        {
            using var server = new FakeOpenCodeServer();
            var childSessionId = "ses-child-history-safe";
            await using (var session = await server.CreateSessionAsync(
                             storageRoot: storageRoot,
                             persistenceOptions: new OpenCodePersistenceOptions { Enabled = true, AutosaveEnabled = false },
                             existingSessionId: server.SessionId,
                             restoreLatestAutosaveOnStart: false))
            {
                server.SetMessages(session.SessionId, [server.CreateTaskMessage("msg-task-seed-safe", "call-task-seed-safe", childSessionId, session.SessionId)]);
                server.SetExactTaskChildSessions(("msg-task-seed-safe", "call-task-seed-safe", childSessionId, session.SessionId));
                server.SetPermissions(childSessionId, [server.CreateApproval("perm-child-seed-safe", "edit", "call-child-seed-safe", "msg-child-seed-safe", sessionId: childSessionId)]);

                await InvokeRefreshAllAsync(
                    session,
                    OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.Approval,
                    CancellationToken.None);

                var routed = Assert.IsAssignableFrom<IOpenCodeRoutedPendingInteractionSession>(session);
                var request = routed.RoutedPendingApproval;
                Assert.NotNull(request);
                await routed.RespondToRoutedApprovalAsync(request!, new OpenCodeApprovalDecision("perm-child-seed-safe", OpenCodeApprovalReply.Always));

                AssertApprovalHistoryRecordSessionIds(storageRoot, childSessionId);
            }

            var replyCountBeforeRestart = server.PermissionReplyCount;
            server.SetMessages(server.SessionId, [server.CreateTaskMessage("msg-task-reuse-safe", "call-task-reuse-safe", childSessionId, server.SessionId)]);
            server.SetExactTaskChildSessions(("msg-task-reuse-safe", "call-task-reuse-safe", childSessionId, server.SessionId));
            server.SetPermissions(childSessionId, [server.CreateApproval("perm-child-reuse-safe", "edit", "call-child-reuse-safe", "msg-child-reuse-safe", sessionId: childSessionId)]);

            await using (var restarted = await server.CreateSessionAsync(
                             storageRoot: storageRoot,
                             persistenceOptions: new OpenCodePersistenceOptions { Enabled = true, AutosaveEnabled = false },
                             existingSessionId: server.SessionId,
                             restoreLatestAutosaveOnStart: false))
            {
                await InvokeRefreshAllAsync(
                    restarted,
                    OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.Approval,
                    CancellationToken.None);

                await WaitUntilAsync(
                    () => server.PermissionReplyCount > replyCountBeforeRestart,
                    TimeSpan.FromSeconds(3));

                var restartedRouted = Assert.IsAssignableFrom<IOpenCodeRoutedPendingInteractionSession>(restarted);
                Assert.Null(restarted.PendingApproval);
                Assert.Null(restartedRouted.RoutedPendingApproval);
                Assert.NotNull(server.LastPermissionReplyBodyJson);
                using var document = JsonDocument.Parse(server.LastPermissionReplyBodyJson!);
                Assert.Equal("once", document.RootElement.GetProperty("reply").GetString());
                AssertApprovalHistoryRecordSessionIds(storageRoot, childSessionId);
                AssertNoPermissionReplyUsedAlways(server);
            }
        }
        finally
        {
            Directory.Delete(storageRoot, recursive: true);
        }
    }

    [Theory]
    [InlineData("orphan")]
    [InlineData("background")]
    [InlineData("cross-boundary")]
    public async Task ApprovalHistoryAlwaysGrantDoesNotAutoReplyUnsafeChildRows(string unsafeBinding)
    {
        var storageRoot = CreateTemporaryDirectory();
        try
        {
            using var server = new FakeOpenCodeServer();
            var childSessionId = "ses-child-history";
            await using (var session = await server.CreateSessionAsync(
                             storageRoot: storageRoot,
                             persistenceOptions: new OpenCodePersistenceOptions { Enabled = true, AutosaveEnabled = false },
                             existingSessionId: server.SessionId,
                             restoreLatestAutosaveOnStart: false))
            {
                server.SetMessages(session.SessionId, [server.CreateTaskMessage("msg-task-seed", "call-task-seed", childSessionId, session.SessionId)]);
                server.SetExactTaskChildSessions(("msg-task-seed", "call-task-seed", childSessionId, session.SessionId));
                server.SetPermissions(childSessionId, [server.CreateApproval("perm-child-seed", "edit", "call-child-seed", "msg-child-seed", sessionId: childSessionId)]);

                await InvokeRefreshAllAsync(
                    session,
                    OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.Approval,
                    CancellationToken.None);

                var routed = Assert.IsAssignableFrom<IOpenCodeRoutedPendingInteractionSession>(session);
                var request = routed.RoutedPendingApproval;
                Assert.NotNull(request);
                await routed.RespondToRoutedApprovalAsync(request!, new OpenCodeApprovalDecision("perm-child-seed", OpenCodeApprovalReply.Always));
            }

            server.SetMessages(server.SessionId, unsafeBinding switch
            {
                "orphan" => Array.Empty<object>(),
                "background" => new[] { server.CreateTaskMessage("msg-task-background", "call-task-background", childSessionId, server.SessionId, status: "completed") },
                "cross-boundary" => new[] { server.CreateTaskMessage("msg-task-cross", "call-task-cross", childSessionId, "ses-other-parent") },
                _ => throw new ArgumentOutOfRangeException(nameof(unsafeBinding)),
            });
            server.SetPermissions(childSessionId, [server.CreateApproval("perm-child-reuse", "edit", "call-child-reuse", "msg-child-reuse", sessionId: childSessionId)]);
            var replyCountBeforeUnsafeRefresh = server.PermissionReplyCount;

            await using var restarted = await server.CreateSessionAsync(
                storageRoot: storageRoot,
                persistenceOptions: new OpenCodePersistenceOptions { Enabled = true, AutosaveEnabled = false },
                existingSessionId: server.SessionId,
                restoreLatestAutosaveOnStart: false);

            await InvokeRefreshAllAsync(
                restarted,
                OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.Approval,
                CancellationToken.None);

            var restartedRouted = Assert.IsAssignableFrom<IOpenCodeRoutedPendingInteractionSession>(restarted);
            Assert.Equal(replyCountBeforeUnsafeRefresh, server.PermissionReplyCount);
            Assert.Null(restarted.PendingApproval);
            Assert.Null(restartedRouted.RoutedPendingApproval);
        }
        finally
        {
            Directory.Delete(storageRoot, recursive: true);
        }
    }

    [Fact]
    public async Task RoutedChildPendingStateClearsWhenActiveSessionStateClears()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var childSessionId = "ses-child-reset";
        server.SetMessages(session.SessionId, [server.CreateTaskMessage("msg-task-reset", "call-task-reset", childSessionId, session.SessionId)]);
        server.SetExactTaskChildSessions(("msg-task-reset", "call-task-reset", childSessionId, session.SessionId));
        server.SetPermissions(childSessionId, [server.CreateApproval("perm-child-reset", "edit", "call-child-reset", "msg-child-reset", sessionId: childSessionId)]);

        await InvokeRefreshAllAsync(
            session,
            OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.Approval,
            CancellationToken.None);

        var routed = Assert.IsAssignableFrom<IOpenCodeRoutedPendingInteractionSession>(session);
        Assert.NotNull(routed.RoutedPendingApproval);

        InvokeClearActiveSessionState(session);

        Assert.Null(session.PendingApproval);
        Assert.Null(routed.RoutedPendingApproval);
    }

    [Fact]
    public async Task RoutedChildPendingStateClearsAndNotifiesWhenTaskBindingBecomesUnsafe()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var childSessionId = "ses-child-stale-binding";
        server.SetMessages(session.SessionId, [server.CreateTaskMessage("msg-task-stale", "call-task-stale", childSessionId, session.SessionId)]);
        server.SetExactTaskChildSessions(("msg-task-stale", "call-task-stale", childSessionId, session.SessionId));
        server.SetPermissions(childSessionId, [server.CreateApproval("perm-child-stale", "edit", "call-child-stale", "msg-child-stale", sessionId: childSessionId)]);

        await InvokeRefreshAllAsync(
            session,
            OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.Approval,
            CancellationToken.None);

        var routed = Assert.IsAssignableFrom<IOpenCodeRoutedPendingInteractionSession>(session);
        Assert.NotNull(routed.RoutedPendingApproval);

        var observedKinds = new ConcurrentQueue<OpenCodeSessionChangeKind>();
        session.Changed += (_, args) => observedKinds.Enqueue(args.Kind);
        server.SetMessages(session.SessionId, [server.CreateTaskMessage("msg-task-stale", "call-task-stale", childSessionId, session.SessionId, status: "completed")]);

        await InvokeRefreshAllAsync(
            session,
            OpenCodeSessionChangeKind.Transcript,
            CancellationToken.None);

        Assert.Null(routed.RoutedPendingApproval);
        Assert.Contains(observedKinds, kind => kind.HasFlag(OpenCodeSessionChangeKind.Approval));
    }

    [Theory(Skip = "Child-session operator fanout is supported and covered only by the managed-global topology.")]
    [InlineData("permission.asked")]
    [InlineData("question.asked")]
    public async Task SafeChildOperatorEventsRefreshRoutedPendingStateDespiteSessionMismatch(string eventType)
    {
        using var server = new FakeOpenCodeServer();
        server.RejectFilteredEventStreams();
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => server.EventRequestPaths.Any(path => path == "/event"), TimeSpan.FromSeconds(3));

        var childSessionId = "ses-child-operator-event";
        server.SetMessages(session.SessionId, [server.CreateTaskMessage("msg-task-operator-event", "call-task-operator-event", childSessionId, session.SessionId)]);
        server.SetExactTaskChildSessions(("msg-task-operator-event", "call-task-operator-event", childSessionId, session.SessionId));
        await InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.Transcript, CancellationToken.None);

        var messageRequests = server.CountRequests($"/session/{session.SessionId}/message");
        var childrenRequests = server.CountRequests($"/session/{session.SessionId}/children");
        var permissionRequests = server.CountRequests("/permission");
        var questionRequests = server.CountRequests("/question");
        var routed = Assert.IsAssignableFrom<IOpenCodeRoutedPendingInteractionSession>(session);

        if (eventType.StartsWith("permission", StringComparison.Ordinal))
        {
            server.SetPermissions(childSessionId, [server.CreateApproval("perm-child-event", "edit", "call-child-event", "msg-child-event", sessionId: childSessionId)]);
        }
        else
        {
            server.SetQuestions(childSessionId, [server.CreateSafeQuestion("question-child-event", childSessionId, "call-child-event", "msg-child-event")]);
        }

        server.PushEvent(eventType, new { sessionID = childSessionId });

        if (eventType.StartsWith("permission", StringComparison.Ordinal))
        {
            await WaitUntilAsync(() => routed.RoutedPendingApproval?.RequestId == "perm-child-event", TimeSpan.FromSeconds(3));
        }
        else
        {
            await WaitUntilAsync(() => routed.RoutedPendingQuestion?.RequestId == "question-child-event", TimeSpan.FromSeconds(3));
        }

        Assert.True(server.CountRequests("/permission") > permissionRequests);
        Assert.True(server.CountRequests("/question") > questionRequests);
        Assert.True(server.CountRequests($"/session/{session.SessionId}/message") > messageRequests);
        Assert.True(server.CountRequests($"/session/{session.SessionId}/children") > childrenRequests);
    }

    [Fact]
    public async Task ReconnectBaselineMaterializesAllAuthoritativeRoutes()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => server.CountRequests("/session/status") >= 1, TimeSpan.FromSeconds(3));

        var permissionRequests = server.CountRequests("/permission");
        var questionRequests = server.CountRequests("/question");
        var todoRequests = server.CountRequests($"/session/{session.SessionId}/todo");
        var transcriptWindowRequests = server.CountRequests($"/session/{session.SessionId}/transcript_window");
        var childrenRequests = server.CountRequests($"/session/{session.SessionId}/children");
        var sessionInfoRequests = server.CountRequests($"/session/{session.SessionId}");
        server.SetPermissions(session.SessionId, [server.CreateApproval("perm-reconnect", "edit")]);

        server.CloseEventStreams();

        await WaitUntilAsync(
            () => session.PendingApproval?.RequestId == "perm-reconnect"
                && server.CountRequests("/permission") > permissionRequests
                && server.CountRequests("/question") > questionRequests,
            TimeSpan.FromSeconds(5));

        Assert.True(server.CountRequests($"/session/{session.SessionId}/todo") > todoRequests);
        Assert.True(server.CountRequests($"/session/{session.SessionId}/transcript_window") > transcriptWindowRequests);
        Assert.True(server.CountRequests($"/session/{session.SessionId}/children") > childrenRequests);
        Assert.True(server.CountRequests($"/session/{session.SessionId}") > sessionInfoRequests);
    }

    [Fact]
    public async Task PermissionEventsMaterializeOnlyPermissionAggregate()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => server.CountRequests("/session/status") >= 1, TimeSpan.FromSeconds(3));
        var messageRequests = server.CountRequests($"/session/{session.SessionId}/message");
        var turnsRequests = server.CountRequests($"/session/{session.SessionId}/turns");
        var permissionRequests = server.CountRequests("/permission");
        var questionRequests = server.CountRequests("/question");
        var statusRequests = server.CountRequests("/session/status");

        server.SetPermissions(session.SessionId, [server.CreateApproval("perm-1", "edit")]);
        server.PushEvent("permission.asked", new { sessionID = session.SessionId });

        await WaitUntilAsync(() => session.PendingApproval?.RequestId == "perm-1", TimeSpan.FromSeconds(3));

        Assert.True(server.CountRequests("/permission") > permissionRequests);
        Assert.Equal(questionRequests, server.CountRequests("/question"));
        Assert.Equal(statusRequests, server.CountRequests("/session/status"));
        Assert.Equal(messageRequests, server.CountRequests($"/session/{session.SessionId}/message"));
        Assert.Equal(turnsRequests, server.CountRequests($"/session/{session.SessionId}/turns"));
    }

    [Fact]
    public async Task MalformedTodoEventFaultsWithoutRepairRead()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => server.CountRequests("/session/status") >= 1, TimeSpan.FromSeconds(3));
        var messageRequests = server.CountRequests($"/session/{session.SessionId}/message");
        var turnsRequests = server.CountRequests($"/session/{session.SessionId}/turns");
        var todoRequests = server.CountRequests($"/session/{session.SessionId}/todo");
        var statusRequests = server.CountRequests("/session/status");

        server.PushEvent("todo.updated", new { sessionID = session.SessionId });

        await WaitUntilAsync(() => session.State == OpenCodeSessionState.Faulted, TimeSpan.FromSeconds(3));

        Assert.Equal(todoRequests, server.CountRequests($"/session/{session.SessionId}/todo"));
        Assert.Equal(messageRequests, server.CountRequests($"/session/{session.SessionId}/message"));
        Assert.Equal(turnsRequests, server.CountRequests($"/session/{session.SessionId}/turns"));
        Assert.Equal(statusRequests, server.CountRequests("/session/status"));
    }

    [Fact]
    public async Task PermissionAndQuestionEventsDoNotEscalateToOtherRoutes()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => server.CountRequests("/session/status") >= 1, TimeSpan.FromSeconds(3));

        var messageRequests = server.CountRequests($"/session/{session.SessionId}/message");
        var turnsRequests = server.CountRequests($"/session/{session.SessionId}/turns");
        var childrenRequests = server.CountRequests($"/session/{session.SessionId}/children");
        var sessionInfoRequests = server.CountRequests($"/session/{session.SessionId}");
        var todoRequests = server.CountRequests($"/session/{session.SessionId}/todo");
        var permissionRequests = server.CountRequests("/permission");
        var questionRequests = server.CountRequests("/question");

        server.SetPermissions(session.SessionId, [server.CreateApproval("perm-coalesced", "edit")]);
        server.SetQuestions(session.SessionId, [server.CreateSafeQuestion("question-coalesced")]);
        server.PushEvent("permission.asked", new { sessionID = session.SessionId });
        server.PushEvent("question.asked", new { sessionID = session.SessionId });

        await WaitUntilAsync(
            () => server.CountRequests("/permission") > permissionRequests
                && server.CountRequests("/question") > questionRequests,
            TimeSpan.FromSeconds(3));

        Assert.Equal(messageRequests, server.CountRequests($"/session/{session.SessionId}/message"));
        Assert.Equal(turnsRequests, server.CountRequests($"/session/{session.SessionId}/turns"));
        Assert.Equal(childrenRequests, server.CountRequests($"/session/{session.SessionId}/children"));
        Assert.Equal(sessionInfoRequests, server.CountRequests($"/session/{session.SessionId}"));
        Assert.Equal(todoRequests, server.CountRequests($"/session/{session.SessionId}/todo"));
    }

    [Fact]
    public async Task RuntimeActionResponseDoesNotTriggerRepairReads()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId, [server.CreateUserMessage("msg-user", "please fork")]);
        await using var session = await server.CreateSessionAsync();

        var sessionInfoRequests = server.CountRequests($"/session/{session.SessionId}");
        var childrenRequests = server.CountRequests($"/session/{session.SessionId}/children");
        var todoRequests = server.CountRequests($"/session/{session.SessionId}/todo");
        var turnsRequests = server.CountRequests($"/session/{session.SessionId}/turns");

        var result = await ((IOpenCodeRuntimeActionSession)session).ExecuteRuntimeActionAsync(OpenCodeRuntimeActionKind.Fork);

        Assert.Equal("ses-fork", result.SessionReference?.SessionId);
        Assert.Equal(sessionInfoRequests, server.CountRequests($"/session/{session.SessionId}"));
        Assert.Equal(childrenRequests, server.CountRequests($"/session/{session.SessionId}/children"));
        Assert.Equal(todoRequests, server.CountRequests($"/session/{session.SessionId}/todo"));
        Assert.Equal(turnsRequests, server.CountRequests($"/session/{session.SessionId}/turns"));
    }

    [Fact]
    public async Task ShareAndUnshareSessionInfoEventsRecomputeRuntimeActionOptions()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => server.CountRequests("/session/status") >= 1, TimeSpan.FromSeconds(3));
        Assert.Contains(session.Capabilities.RuntimeActions, action => action.Kind == OpenCodeRuntimeActionKind.Unshare && action.IsDisabled);

        var windowRequests = server.CountRequests($"/session/{session.SessionId}/transcript_window");
        var turnsRequests = server.CountRequests($"/session/{session.SessionId}/turns");
        var sessionInfoRequests = server.CountRequests($"/session/{session.SessionId}");
        var shareResult = await ((IOpenCodeRuntimeActionSession)session).ExecuteRuntimeActionAsync(OpenCodeRuntimeActionKind.Share);

        await WaitUntilAsync(
            () => session.Capabilities.RuntimeActions.Any(action => action.Kind == OpenCodeRuntimeActionKind.Share && action.ShareUri == shareResult.ShareUri)
                && session.Capabilities.RuntimeActions.Any(action => action.Kind == OpenCodeRuntimeActionKind.Unshare && !action.IsDisabled && action.ShareUri == shareResult.ShareUri),
            TimeSpan.FromSeconds(3));
        Assert.Equal(sessionInfoRequests, server.CountRequests($"/session/{session.SessionId}"));
        Assert.Equal(windowRequests, server.CountRequests($"/session/{session.SessionId}/transcript_window"));
        Assert.Equal(turnsRequests, server.CountRequests($"/session/{session.SessionId}/turns"));

        await ((IOpenCodeRuntimeActionSession)session).ExecuteRuntimeActionAsync(OpenCodeRuntimeActionKind.Unshare);

        await WaitUntilAsync(
            () => session.Capabilities.RuntimeActions.Any(action => action.Kind == OpenCodeRuntimeActionKind.Share && action.ShareUri is null)
                && session.Capabilities.RuntimeActions.Any(action => action.Kind == OpenCodeRuntimeActionKind.Unshare && action.IsDisabled && action.ShareUri is null),
            TimeSpan.FromSeconds(3));
    }

    [Fact]
    public async Task StreamingDeltaFlushDoesNotStrandSubThresholdCharacters()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-user", "stream"),
            server.CreateAssistantMessage("msg-stream", string.Empty, "msg-user"),
        ]);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => session.Messages.Any(message => message.Id == "msg-stream"), TimeSpan.FromSeconds(3));

        var transcriptNotifications = 0;
        session.Changed += (_, args) =>
        {
            if (args.HasChange(OpenCodeSessionChangeKind.Transcript))
            {
                Interlocked.Increment(ref transcriptNotifications);
            }
        };
        var notificationsBefore = Volatile.Read(ref transcriptNotifications);

        server.PushEvent("message.part.delta", new
        {
            sessionID = session.SessionId,
            messageID = "msg-stream",
            partID = "0",
            field = "text",
            delta = "a",
        });

        await Task.Delay(45);

        server.PushEvent("message.part.delta", new
        {
            sessionID = session.SessionId,
            messageID = "msg-stream",
            partID = "0",
            field = "text",
            delta = "b",
        });

        await WaitUntilAsync(
            () => Volatile.Read(ref transcriptNotifications) > notificationsBefore
                && session.Messages.Any(message => message.Id == "msg-stream"
                    && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "ab")),
            TimeSpan.FromSeconds(3));
    }

    [Fact]
    public async Task DisposeDrainsPendingStreamingDeltaFlushBeforeStateLockDisposal()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-user", "stream"),
            server.CreateAssistantMessage("msg-stream", string.Empty, "msg-user"),
        ]);
        var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => session.Messages.Any(message => message.Id == "msg-stream"), TimeSpan.FromSeconds(3));

        server.PushEvent("message.part.delta", new
        {
            sessionID = session.SessionId,
            messageID = "msg-stream",
            partID = "0",
            field = "text",
            delta = "a",
        });
        await WaitUntilAsync(
            () => session.Messages.Any(message => message.Id == "msg-stream"
                && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "a")),
            TimeSpan.FromSeconds(3));

        await session.DisposeAsync();
        Assert.Equal(OpenCodeSessionState.Disposed, session.State);
    }

    [Fact]
    public async Task DiagnosticRefreshSummariesIncludeSafeRoutePlanMetadata()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();

        await session.SubmitAsync("diagnostic route metadata");
        await InvokeRefreshAllAsync(
            session,
            OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.State,
            CancellationToken.None,
            "submit",
            direct: true);

        await WaitUntilAsync(
            () =>
            {
                var trace = session.ExportDiagnosticTraceWindows();
                return trace.Current?.RefreshSummaries.Any(summary => summary.Source == "submit") == true
                    || trace.Completed.Any(window => window.RefreshSummaries.Any(summary => summary.Source == "submit"));
            },
            TimeSpan.FromSeconds(3));

        var trace = session.ExportDiagnosticTraceWindows();
        var summary = trace.Current?.RefreshSummaries.LastOrDefault(item => item.Source == "submit")
            ?? trace.Completed.Reverse().SelectMany(window => window.RefreshSummaries.Reverse()).First(item => item.Source == "submit");
        Assert.Equal("FastTranscriptRepair", summary.RoutePlan);
        Assert.Contains("session.transcript-window", summary.SelectedRoutes, StringComparison.Ordinal);
        Assert.Contains("session.status", summary.SelectedRoutes, StringComparison.Ordinal);
        Assert.DoesNotContain("work-boundary", summary.SelectedRoutes, StringComparison.Ordinal);
        Assert.DoesNotContain("work-boundary", summary.SkippedRoutes, StringComparison.Ordinal);
        Assert.Contains("permission", summary.SkippedRoutes, StringComparison.Ordinal);
        Assert.DoesNotContain(session.SessionId, summary.RoutePlan, StringComparison.Ordinal);
        Assert.DoesNotContain(session.SessionId, summary.SelectedRoutes, StringComparison.Ordinal);
        Assert.DoesNotContain(session.SessionId, summary.SkippedRoutes, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EventStreamConnectsWithActiveSessionFilterAndKeepsLocalSessionFiltering()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();

        Assert.Contains(server.EventRequestPaths, path => path == $"/event?sessionID={Uri.EscapeDataString(session.SessionId)}");

        server.PushEvent("session.status", new
        {
            sessionID = "ses_other",
            status = new
            {
                type = "busy",
            },
        });

        await Task.Delay(300);
        Assert.Equal(OpenCodeSessionState.Ready, session.State);
        Assert.Equal("Ready", session.StatusText);

        server.SetStatus(session.SessionId, new
        {
            type = "retry",
            attempt = 3,
            message = "warming provider",
        });
        server.PushEvent("session.status", new
        {
            sessionID = session.SessionId,
            status = new
            {
                type = "retry",
                attempt = 3,
                message = "warming provider",
            },
        });

        await WaitUntilAsync(
            () => session.State == OpenCodeSessionState.Running
                && session.StatusText == "Retrying (attempt 3): warming provider",
            TimeSpan.FromSeconds(3));
    }

    [Fact]
    public async Task FilteredReconnectKeepsWritesClosedUntilCurrentBaselineCompletes()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var baselineGate = server.DelayNextMessageRefreshRequest();
        var promptRequests = server.CountRequests($"/session/{session.SessionId}/prompt_async");

        server.CloseEventStreams();
        await baselineGate.Started.WaitAsync(TimeSpan.FromSeconds(3));
        await WaitUntilAsync(
            () => session.TranscriptWindow.Status == OpenCodeTranscriptWindowStatus.Stale,
            TimeSpan.FromSeconds(3));

        var submitError = await Assert.ThrowsAsync<InvalidOperationException>(() => session.SubmitAsync("must remain closed"));
        Assert.Contains("ordinary writes are closed", submitError.Message, StringComparison.Ordinal);
        Assert.Equal(promptRequests, server.CountRequests($"/session/{session.SessionId}/prompt_async"));

        baselineGate.Release();
        await WaitUntilAsync(
            () => session.TranscriptWindow.Status == OpenCodeTranscriptWindowStatus.Complete,
            TimeSpan.FromSeconds(3));

        await session.SubmitAsync("baseline complete");
        Assert.Equal(promptRequests + 1, server.CountRequests($"/session/{session.SessionId}/prompt_async"));
    }

    [Fact]
    public async Task StreamDiagnosticsSendsPromptCorrelationAndRetainsUpstreamSnapshotWithoutRawPrompt()
    {
        var previous = Environment.GetEnvironmentVariable(OpenCodeRuntimeStreamDiagnostics.EnvironmentVariableName);
        try
        {
            Environment.SetEnvironmentVariable(OpenCodeRuntimeStreamDiagnostics.EnvironmentVariableName, "1");
            using var server = new FakeOpenCodeServer();
            await using var session = await server.CreateSessionAsync();

            await session.SubmitAsync("SECRET_STREAM_DIAGNOSTIC_PROMPT");

            Assert.Matches("^ocav-[a-f0-9]{24}$", server.LastPromptDiagnosticHeader ?? string.Empty);
            await WaitUntilAsync(
                () => session.ExportDiagnosticTraceWindows().Current?.UpstreamChain.EventCount > 0,
                TimeSpan.FromSeconds(3));
            var window = session.ExportDiagnosticTraceWindows().Current!;
            var json = JsonSerializer.Serialize(window);

            Assert.True(window.UpstreamChain.Enabled);
            Assert.Equal("opencode.avalonia.stream.diagnostics.v1", window.UpstreamChain.SchemaMarker);
            Assert.True(window.UpstreamChain.CorrelationMatched);
            Assert.True(window.RouteCorrelation.PromptCorrelationLabelSent);
            Assert.True(window.RouteCorrelation.UpstreamRouteCorrelationMatched);
            Assert.True(window.ProtocolProbe.Enabled);
            Assert.Contains(window.Events, entry => entry.Phase == "route-correlation" && entry.Action == "header-sent");
            Assert.DoesNotContain("SECRET_STREAM_DIAGNOSTIC_PROMPT", json, StringComparison.Ordinal);
        }
        finally
        {
            Environment.SetEnvironmentVariable(OpenCodeRuntimeStreamDiagnostics.EnvironmentVariableName, previous);
        }
    }

    [Fact]
    public async Task EventStreamRestartsForReplacementSession()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var originalSessionId = session.SessionId;
        var replacementSessionId = $"ses_{Guid.NewGuid():N}";

        server.QueueNextSessionId(replacementSessionId);
        await session.StartNewConversationAsync();
        await session.SubmitAsync("Continue in replacement session.");

        await WaitUntilAsync(
            () => server.EventRequestPaths.Any(path => path == $"/event?sessionID={Uri.EscapeDataString(replacementSessionId)}"),
            TimeSpan.FromSeconds(3));

        server.SetMessages(originalSessionId, [server.CreateAssistantMessage("msg_old", "OLD")]);
        server.PushEvent("message.updated", new
        {
            sessionID = originalSessionId,
            info = new
            {
                id = "msg_old",
                sessionID = originalSessionId,
            },
        });

        await Task.Delay(300);
        Assert.DoesNotContain(session.Messages, message =>
            message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "OLD"));

        server.SetMessages(replacementSessionId, [server.CreateAssistantMessage("msg_new", "NEW")]);
        server.PushEvent("message.updated", new
        {
            sessionID = replacementSessionId,
            info = new
            {
                id = "msg_new",
                sessionID = replacementSessionId,
            },
        });

        await WaitUntilAsync(
            () => session.SessionId == replacementSessionId
                && session.Messages.Any(message =>
                    message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "NEW")),
            TimeSpan.FromSeconds(3));
    }

    [Fact]
    public async Task DiagnosticsCaptureSseRefreshAndTurnsHistoryWithoutRawPayloadByDefault()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-user", "Inspect state"),
            server.CreateAssistantMessage("msg-final", "Ready", "msg-user", "stop"),
        ]);
        server.SetTurnsPayload(server.SessionId, new
        {
            turns = new[]
            {
                new
                {
                    id = "work-1",
                    startMessageID = "msg-user",
                    intermediateMessageIDs = Array.Empty<string>(),
                    compactionBoundaryMessageIDs = Array.Empty<string>(),
                    finalOutputMessageID = "msg-final",
                    status = "complete",
                },
            },
        });
        await using var session = await server.CreateSessionAsync();
        var completedRefreshes = session.ExportDiagnosticSnapshot().Refreshes.Count(entry =>
            entry.Phase == "complete" && entry.WorkBoundariesAfter == 1);

        server.PushEvent("message.updated", new
        {
            sessionID = session.SessionId,
            info = new
            {
                id = "msg-final",
                sessionID = session.SessionId,
            },
        });

        await WaitUntilAsync(
            () => session.ExportDiagnosticSnapshot().Refreshes.Count(entry =>
                entry.Phase == "complete" && entry.WorkBoundariesAfter == 1) > completedRefreshes,
            TimeSpan.FromSeconds(3));

        var snapshot = session.ExportDiagnosticSnapshot(historyLimit: 100, includeRawPayload: false);
        Assert.Contains(snapshot.Events, entry => entry.Kind == "sse" && entry.EventType == "message.updated" && entry.SessionMatched == true && entry.RawPayload is null);
        Assert.Contains(snapshot.Events, entry => entry.Kind == "refresh" && entry.Action == "queued");
        Assert.Contains(snapshot.Events, entry => entry.Kind == "transcript-window" && entry.Action.StartsWith("loaded:", StringComparison.Ordinal));
        Assert.Contains(snapshot.Refreshes, entry => entry.Phase == "complete" && entry.WorkBoundariesAfter == 1);
    }

    [Fact]
    public async Task DiagnosticsHardDisablesRawPayloadExportAndRedactsRefreshErrors()
    {
        var credentials = OpenCodeSidecarConnectionCredentials.CreateForTesting(
            "opencodeavalonia",
            "diagnostic-secret/with+symbols=");
        var encodedAuthorization = LowercasePercentHex(Uri.EscapeDataString(credentials.Authorization.ToString()));
        var formAuthorization = "Basic+" + LowercasePercentHex(Uri.EscapeDataString(credentials.Authorization.Parameter!));
        var sensitiveText = $"leak {credentials.Password} {credentials.Authorization} {credentials.Authorization.Parameter} {encodedAuthorization} {formAuthorization}";
        await using var session = CreateUninitializedSessionWithCredentials(credentials);

        InvokeRecordDiagnosticEvent(session, sensitiveText);
        InvokeRecordDiagnosticRefresh(session, sensitiveText);

        var snapshot = session.ExportDiagnosticSnapshot(includeRawPayload: true);
        var rawPayload = Assert.Single(snapshot.Events, entry => entry.EventType == "credential.leaked").RawPayload;
        var refreshError = Assert.Single(snapshot.Refreshes, entry => entry.Phase == "failed").Error;

        Assert.Null(rawPayload);
        Assert.NotNull(refreshError);
        AssertRedactedCredentials(refreshError!, credentials, encodedAuthorization, formAuthorization);
    }

    [Fact]
    public async Task PermissionDebugProjectionReportsRelevantOperatorEventsWithoutPayloads()
    {
        await using var session = CreateUninitializedSessionWithCredentials(
            OpenCodeSidecarConnectionCredentials.CreateForTesting("opencodeavalonia", "test-password"));

        InvokeRecordDiagnosticEvent(session, "SECRET_RAW_PERMISSION_PAYLOAD", "permission.asked", sessionMatched: false, action: "received");

        var projection = session.ExportPermissionDebugProjection("approval-target", "child-session");

        Assert.Equal(1, projection.RecentRelevantEventCount);
        Assert.Equal("permission.asked", projection.LastRelevantEventType);
        Assert.Equal("received", projection.LastRelevantEventAction);
        Assert.True(projection.ChildOperatorEventObserved);
        Assert.False(projection.PermissionRouteObserved);
        Assert.Null(projection.PermissionRouteContainedTarget);
        Assert.Null(projection.RoutedSelectedContainedTarget);
        Assert.Equal("none", projection.ChildOperatorRepair.State);
        Assert.DoesNotContain("SECRET_RAW_PERMISSION_PAYLOAD", JsonSerializer.Serialize(projection), StringComparison.Ordinal);
    }

    [Fact]
    public async Task PermissionDebugProjectionUsesExactLatestRequestSessionTargetPair()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        const string targetRequestId = "perm-target-pair";
        const string targetSessionId = "child-target-pair";
        const string otherSessionId = "child-other-pair";

        server.SetPermissions(targetSessionId, [server.CreateApproval(targetRequestId, "edit", sessionId: targetSessionId)]);
        server.SetPermissions(otherSessionId, [server.CreateApproval("perm-other-pair", "edit", sessionId: otherSessionId)]);
        await InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.Approval, CancellationToken.None);

        var matched = session.ExportPermissionDebugProjection(targetRequestId, targetSessionId);
        var crossPaired = session.ExportPermissionDebugProjection(targetRequestId, otherSessionId);
        Assert.True(matched.PermissionRouteObserved);
        Assert.True(matched.PermissionRouteContainedTarget);
        Assert.False(matched.RoutedSelectedContainedTarget);
        Assert.Equal("applied", matched.LatestPermissionRouteApplyStatus);
        Assert.Equal(1, matched.TargetSessionRequestCount);
        Assert.Contains(matched.TargetSessionRequestIdCounts, count => count.Id == targetRequestId && count.Count == 1);
        Assert.True(matched.PermissionRouteTargetPresenceCount >= 1);
        Assert.True(crossPaired.PermissionRouteObserved);
        Assert.False(crossPaired.PermissionRouteContainedTarget);
        Assert.Equal(0, crossPaired.PermissionRouteTargetPresenceCount);

        server.SetPermissions(targetSessionId, []);
        await InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.Approval, CancellationToken.None);

        var stale = session.ExportPermissionDebugProjection(targetRequestId, targetSessionId);
        Assert.True(stale.PermissionRouteObserved);
        Assert.False(stale.PermissionRouteContainedTarget);
        Assert.True(stale.PermissionRouteTargetPresenceCount >= 1);
    }

    [Fact]
    public async Task DiagnosticEventLossTreeSelectsFirstMissingAdjacentUpstreamHop()
    {
        await using var session = CreateUninitializedSessionWithCredentials(
            OpenCodeSidecarConnectionCredentials.CreateForTesting("opencodeavalonia", "test-password"));
        const string correlation = "ocav-111111111111111111111111";

        InvokeStartDiagnosticTraceWindow(session, "submit", correlation);
        InvokeRecordUpstreamStreamDiagnostics(session, correlation,
            new { seq = 1, relativeMs = 1, stage = "provider.stream", action = "chunk", eventType = "text-delta", length = 5, correlation },
            new { seq = 2, relativeMs = 2, stage = "session.updatePartDelta", action = "returned", eventType = "message.part.delta", correlation },
            new { seq = 3, relativeMs = 3, stage = "bus.publish", action = "published", eventType = "message.part.delta", correlation });

        var window = session.ExportDiagnosticTraceWindows().Current;

        Assert.NotNull(window);
        Assert.Equal("processor-delta-missing", window!.EventLossTree.Classification);
        Assert.Equal("processor.delta", window.EventLossTree.FirstMissingStage);
    }

    [Fact]
    public async Task DiagnosticEventLossTreeRequiresProviderDeltaNotStartEndOnly()
    {
        await using var session = CreateUninitializedSessionWithCredentials(
            OpenCodeSidecarConnectionCredentials.CreateForTesting("opencodeavalonia", "test-password"));
        const string correlation = "ocav-333333333333333333333333";

        InvokeStartDiagnosticTraceWindow(session, "submit", correlation);
        InvokeRecordUpstreamStreamDiagnostics(session, correlation,
            new { seq = 1, relativeMs = 1, stage = "provider.stream", action = "start", correlation },
            new { seq = 2, relativeMs = 2, stage = "provider.stream", action = "end", correlation });

        var window = session.ExportDiagnosticTraceWindows().Current;

        Assert.NotNull(window);
        Assert.Equal("provider-boundary-missing", window!.EventLossTree.Classification);
        Assert.Equal("provider.stream", window.EventLossTree.FirstMissingStage);
    }

    [Fact]
    public async Task DiagnosticEventLossTreeRequiresBusPublishSuccessBeforeGlobalHop()
    {
        await using var session = CreateUninitializedSessionWithCredentials(
            OpenCodeSidecarConnectionCredentials.CreateForTesting("opencodeavalonia", "test-password"));
        const string correlation = "ocav-444444444444444444444444";

        InvokeStartDiagnosticTraceWindow(session, "submit", correlation);
        InvokeRecordUpstreamStreamDiagnostics(session, correlation,
            new { seq = 1, relativeMs = 1, stage = "provider.stream", action = "chunk", eventType = "text-delta", length = 5, correlation },
            new { seq = 2, relativeMs = 2, stage = "processor.delta", action = "updated", eventType = "text-delta", length = 5, correlation },
            new { seq = 3, relativeMs = 3, stage = "session.updatePartDelta", action = "returned", eventType = "message.part.delta", correlation },
            new { seq = 4, relativeMs = 4, stage = "bus.publish", action = "attempt", eventType = "message.part.delta", correlation });

        var window = session.ExportDiagnosticTraceWindows().Current;

        Assert.NotNull(window);
        Assert.Equal("bus-publish-missing", window!.EventLossTree.Classification);
        Assert.Equal("bus.publish", window.EventLossTree.FirstMissingStage);
    }

    [Fact]
    public async Task DiagnosticEventLossTreeClassifiesMissingGlobalBusAfterPublishedBusHop()
    {
        await using var session = CreateUninitializedSessionWithCredentials(
            OpenCodeSidecarConnectionCredentials.CreateForTesting("opencodeavalonia", "test-password"));
        const string correlation = "ocav-555555555555555555555555";

        InvokeStartDiagnosticTraceWindow(session, "submit", correlation);
        InvokeRecordUpstreamStreamDiagnostics(session, correlation,
            new { seq = 1, relativeMs = 1, stage = "provider.stream", action = "chunk", eventType = "text-delta", length = 5, correlation },
            new { seq = 2, relativeMs = 2, stage = "processor.delta", action = "updated", eventType = "text-delta", length = 5, correlation },
            new { seq = 3, relativeMs = 3, stage = "session.updatePartDelta", action = "returned", eventType = "message.part.delta", correlation },
            new { seq = 4, relativeMs = 4, stage = "bus.publish", action = "published", eventType = "message.part.delta", correlation });

        var window = session.ExportDiagnosticTraceWindows().Current;

        Assert.NotNull(window);
        Assert.Equal("global-bus-emit-missing", window!.EventLossTree.Classification);
        Assert.Equal("global.bus", window.EventLossTree.FirstMissingStage);
    }

    [Fact]
    public async Task DiagnosticEventLossTreeAcceptsGlobalBusSuccessBeforeRouteHop()
    {
        await using var session = CreateUninitializedSessionWithCredentials(
            OpenCodeSidecarConnectionCredentials.CreateForTesting("opencodeavalonia", "test-password"));
        const string correlation = "ocav-666666666666666666666666";

        InvokeStartDiagnosticTraceWindow(session, "submit", correlation);
        InvokeRecordUpstreamStreamDiagnostics(session, correlation,
            new { seq = 1, relativeMs = 1, stage = "provider.stream", action = "chunk", eventType = "text-delta", length = 5, correlation },
            new { seq = 2, relativeMs = 2, stage = "processor.delta", action = "updated", eventType = "text-delta", length = 5, correlation },
            new { seq = 3, relativeMs = 3, stage = "session.updatePartDelta", action = "returned", eventType = "message.part.delta", correlation },
            new { seq = 4, relativeMs = 4, stage = "bus.publish", action = "published", eventType = "message.part.delta", correlation },
            new { seq = 5, relativeMs = 5, stage = "bus.global", action = "emit-returned", eventType = "message.part.delta", correlation });

        var window = session.ExportDiagnosticTraceWindows().Current;

        Assert.NotNull(window);
        Assert.Equal("route-write-missing", window!.EventLossTree.Classification);
        Assert.Equal("route.event.write", window.EventLossTree.FirstMissingStage);
    }

    [Fact]
    public async Task DiagnosticEventLossTreeRejectsRouteConnectDisconnectOnly()
    {
        await using var session = CreateUninitializedSessionWithCredentials(
            OpenCodeSidecarConnectionCredentials.CreateForTesting("opencodeavalonia", "test-password"));
        const string correlation = "ocav-777777777777777777777777";

        InvokeStartDiagnosticTraceWindow(session, "submit", correlation);
        InvokeRecordUpstreamStreamDiagnostics(session, correlation,
            new { seq = 1, relativeMs = 1, stage = "provider.stream", action = "chunk", eventType = "text-delta", length = 5, correlation },
            new { seq = 2, relativeMs = 2, stage = "processor.delta", action = "updated", eventType = "text-delta", length = 5, correlation },
            new { seq = 3, relativeMs = 3, stage = "session.updatePartDelta", action = "returned", eventType = "message.part.delta", correlation },
            new { seq = 4, relativeMs = 4, stage = "bus.publish", action = "published", eventType = "message.part.delta", correlation },
            new { seq = 5, relativeMs = 5, stage = "global.bus", action = "emit", eventType = "message.part.delta", correlation },
            new { seq = 6, relativeMs = 6, stage = "route.event", action = "connect", correlation },
            new { seq = 7, relativeMs = 7, stage = "route.event", action = "disconnect", correlation });

        var window = session.ExportDiagnosticTraceWindows().Current;

        Assert.NotNull(window);
        Assert.Equal("route-write-missing", window!.EventLossTree.Classification);
        Assert.Equal("route.event.write", window.EventLossTree.FirstMissingStage);
    }

    [Fact]
    public async Task DiagnosticEventLossTreeAcceptsUsefulRouteProbeEvidence()
    {
        await using var session = CreateUninitializedSessionWithCredentials(
            OpenCodeSidecarConnectionCredentials.CreateForTesting("opencodeavalonia", "test-password"));
        const string correlation = "ocav-888888888888888888888888";

        InvokeStartDiagnosticTraceWindow(session, "submit", correlation);
        InvokeRecordUpstreamStreamDiagnostics(session, correlation,
            new { seq = 1, relativeMs = 1, stage = "provider.stream", action = "chunk", eventType = "text-delta", length = 5, correlation },
            new { seq = 2, relativeMs = 2, stage = "processor.delta", action = "updated", eventType = "text-delta", length = 5, correlation },
            new { seq = 3, relativeMs = 3, stage = "session.updatePartDelta", action = "returned", eventType = "message.part.delta", correlation },
            new { seq = 4, relativeMs = 4, stage = "bus.publish", action = "published", eventType = "message.part.delta", correlation },
            new { seq = 5, relativeMs = 5, stage = "global.bus", action = "emit", eventType = "message.part.delta", correlation });
        InvokeUpdateDiagnosticProtocolProbeSnapshot(session, new OpenCodeStreamingProtocolProbeSnapshot(
            AllRoutesReadyBeforePromptPost: true,
            SubscriptionRaceSuspected: false,
            DroppedEventCount: 0,
            Routes:
            [
                new OpenCodeStreamingProtocolProbeRouteSnapshot(
                    RouteMode: "instance-event-filtered",
                    ConnectState: "connected",
                    ReadyBeforePromptPost: true,
                    PromptPostStartedAtUtc: DateTimeOffset.UtcNow,
                    RawEventsRead: 1,
                    ParsedEvents: 1,
                    MessagePartDeltaCount: 1,
                    MessagePartUpdatedCount: 0,
                    MessageUpdatedCount: 0,
                    SessionStatusCount: 0,
                    SessionErrorCount: 0,
                    HeartbeatCount: 0,
                    MalformedCount: 0,
                    DroppedEventCount: 0,
                    FirstEventAfterConnectMs: 1,
                    FirstUsefulEventAfterPromptStartMs: 1,
                    EndState: "active",
                    EventShapeCategory: "bus-payload",
                    UsefulEventCount: 3,
                    LastUsefulEventAfterPromptStartMs: 650,
                    MaxUsefulInterEventGapMs: 520,
                    AverageUsefulInterEventGapMs: 324,
                    UsefulGapOver250MsCount: 1,
                    UsefulGapOver500MsCount: 1,
                    UsefulGapOver1000MsCount: 0,
                    UsefulGapOver1500MsCount: 0,
                    BurstCount: 2,
                    MaxUsefulEventsPerBurst: 2,
                    DeltaLengthMin: 4,
                    DeltaLengthMax: 8,
                    DeltaLengthTotal: 12),
            ]));

        var window = session.ExportDiagnosticTraceWindows().Current;

        Assert.NotNull(window);
        Assert.Equal("runtime-receive-missing", window!.EventLossTree.Classification);
        Assert.Equal("runtime.receive", window.EventLossTree.FirstMissingStage);
        var route = Assert.Single(window.ProtocolProbe.Routes);
        Assert.Equal(3, route.UsefulEventCount);
        Assert.Equal(2, route.BurstCount);
        Assert.Equal(12, route.DeltaLengthTotal);
    }

    [Fact]
    public async Task DiagnosticEventLossTreeDoesNotTreatStatusOnlyRouteEventsAsUsefulTranscriptEvidence()
    {
        await using var session = CreateUninitializedSessionWithCredentials(
            OpenCodeSidecarConnectionCredentials.CreateForTesting("opencodeavalonia", "test-password"));
        const string correlation = "ocav-222222222222222222222222";

        InvokeStartDiagnosticTraceWindow(session, "submit", correlation);
        InvokeRecordUpstreamStreamDiagnostics(session, correlation,
            new { seq = 1, relativeMs = 1, stage = "provider.stream", action = "chunk", eventType = "text-delta", length = 5, correlation },
            new { seq = 2, relativeMs = 2, stage = "processor.delta", action = "observed", eventType = "text-delta", length = 5, correlation },
            new { seq = 3, relativeMs = 3, stage = "session.updatePartDelta", action = "returned", eventType = "message.part.delta", correlation },
            new { seq = 4, relativeMs = 4, stage = "bus.publish", action = "published", eventType = "message.part.delta", correlation },
            new { seq = 5, relativeMs = 5, stage = "global.bus", action = "emit", eventType = "message.part.delta", correlation },
            new { seq = 6, relativeMs = 6, stage = "route.event", action = "write", eventType = "session.status", correlation });
        InvokeRecordDiagnosticTraceEvent(session, "sse", "received", eventType: "session.status");

        var window = session.ExportDiagnosticTraceWindows().Current;

        Assert.NotNull(window);
        Assert.Equal("route-write-missing", window!.EventLossTree.Classification);
        Assert.Equal("route.event.write", window.EventLossTree.FirstMissingStage);
    }

    [Fact]
    public async Task DiagnosticsOmitRawPayloadForIgnoredSessionMismatchEvenWhenRequested()
    {
        await using var session = CreateUninitializedSessionWithCredentials(
            OpenCodeSidecarConnectionCredentials.CreateForTesting("opencodeavalonia", "test-password"));
        var otherSessionPayload = JsonSerializer.Serialize(new
        {
            type = "message.updated",
            properties = new
            {
                sessionID = "ses_other",
                sentinel = "other-session-diagnostic-payload",
            },
        });

        InvokeRecordDiagnosticEvent(
            session,
            otherSessionPayload,
            eventType: "message.updated",
            sessionMatched: false,
            action: "ignored-session-mismatch");

        var entry = Assert.Single(session.ExportDiagnosticSnapshot(includeRawPayload: true).Events, item =>
            item.EventType == "message.updated" && item.Action == "ignored-session-mismatch");
        Assert.Null(entry.RawPayload);
    }

    [Fact]
    public async Task DiagnosticsRecordAppliedStreamingDeltaCadenceWithoutRawText()
    {
        const string deltaSentinel = "SECRET_RAW_DELTA_TEXT_APPLIED";
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-user", "stream"),
            server.CreateAssistantMessage("msg-stream", string.Empty, "msg-user"),
        ]);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(
            () => session.Messages.Any(message => message.Id == "msg-stream"),
            TimeSpan.FromSeconds(3));

        server.PushEvent("message.part.delta", new
        {
            sessionID = session.SessionId,
            messageID = "msg-stream",
            partID = "0",
            field = "text",
            delta = deltaSentinel,
        });
        server.PushEvent("message.part.delta", new
        {
            sessionID = session.SessionId,
            messageID = "msg-stream",
            partID = "0",
            field = "text",
            delta = "b",
        });

        await WaitUntilAsync(
            () => session.ExportDiagnosticSnapshot().Events.Count(entry =>
                entry.Kind == "stream-delta" && entry.Action == "applied" && entry.MessageId == "msg-stream") >= 2,
            TimeSpan.FromSeconds(3));

        var snapshot = session.ExportDiagnosticSnapshot(includeRawPayload: true);
        Assert.All(snapshot.Events, entry => Assert.DoesNotContain(deltaSentinel, entry.RawPayload ?? string.Empty, StringComparison.Ordinal));
        Assert.Contains(snapshot.Events, entry =>
            entry.Kind == "sse"
            && entry.EventType == "message.part.delta"
            && entry.SessionMatched == true
            && entry.Action == "received"
            && entry.RawPayload is null);

        var entries = snapshot.Events
            .Where(entry => entry.Kind == "stream-delta" && entry.Action == "applied" && entry.MessageId == "msg-stream")
            .OrderBy(entry => entry.Sequence)
            .ToArray();
        Assert.True(entries.Length >= 2);
        Assert.Collection(entries.Take(2),
            entry => Assert.Equal(deltaSentinel.Length, entry.DeltaLength),
            entry => Assert.Equal(1, entry.DeltaLength));
        Assert.All(entries, entry =>
        {
            Assert.Equal("message.part.delta", entry.EventType);
            Assert.Equal("0", entry.PartId);
            Assert.True(entry.DeltaApplied);
            Assert.Null(entry.DeltaRejectReason);
            Assert.NotNull(entry.PendingStreamingCharactersBefore);
            Assert.NotNull(entry.PendingStreamingCharactersAfter);
            Assert.NotNull(entry.ReceiveToApplyMs);
            Assert.NotNull(entry.StateLockWaitMs);
            Assert.NotNull(entry.StateLockDurationMs);
            Assert.Null(entry.RawPayload);
        });
        Assert.True(entries[0].TranscriptNotifyEmitted);
        Assert.Contains(entries.Skip(1), entry => entry.MillisecondsSincePreviousStreamingDeltaNotification is not null);
        var window = session.ExportDiagnosticTraceWindows().Current;
        Assert.NotNull(window);
        Assert.True(window!.StreamingDeltas.AppliedCount >= 2);
        Assert.True(window.StreamingDeltas.NotifyEmittedCount >= 1);
        Assert.True(window.StreamingDeltas.DeltaLengthTotal >= deltaSentinel.Length + 1);
        Assert.True(window.StreamingDeltas.MaxDeltaLength >= deltaSentinel.Length);
        Assert.NotNull(window.StreamingDeltas.AverageReceiveToApplyMs);
        Assert.NotNull(window.StreamingDeltas.AverageStateLockDurationMs);
        Assert.Equal(deltaSentinel + "b", GetFirstTextPart(session, "msg-stream"));
    }

    [Fact]
    public async Task ActiveRunPromptFollowUpPostsPromptOnlyWhileBusyAndTracksDistinctSameTextIds()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId, [server.CreateUserMessage("msg-active-root", "start work")]);
        server.SetStatus(server.SessionId, new { type = "busy" });
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => session.State == OpenCodeSessionState.Running, TimeSpan.FromSeconds(3));

        Assert.True(session.Capabilities.SupportsActiveRunPromptFollowUp);

        await ((IOpenCodeActiveRunPromptSession)session).SubmitActiveRunPromptAsync(new OpenCodePromptSubmission("same steer", Array.Empty<OpenCodePromptAttachment>()));
        var firstBody = server.PromptBodyJsons.Last();
        var firstMessageId = ReadPromptMessageId(firstBody);
        Assert.False(string.IsNullOrWhiteSpace(firstMessageId));
        server.SetMessages(session.SessionId,
        [
            server.CreateUserMessage("msg-active-root", "start work"),
            server.CreateUserMessage(firstMessageId, "same steer"),
        ]);
        var messageRequests = server.CountRequests($"/session/{session.SessionId}/message");
        server.PushEvent("session.updated", new { sessionID = session.SessionId });
        await WaitUntilAsync(
            () => server.CountRequests($"/session/{session.SessionId}/message") > messageRequests
                  && session.Messages.Any(message => message.Id == firstMessageId),
            TimeSpan.FromSeconds(3));

        await ((IOpenCodeActiveRunPromptSession)session).SubmitActiveRunPromptAsync(new OpenCodePromptSubmission("same steer", Array.Empty<OpenCodePromptAttachment>()));
        var secondBody = server.PromptBodyJsons.Last();
        var secondMessageId = ReadPromptMessageId(secondBody);

        Assert.NotEqual(firstMessageId, secondMessageId);
        Assert.Equal(2, server.CountRequests($"/session/{session.SessionId}/prompt_async"));
        AssertPromptTextOnlyBody(firstBody, "same steer");
        AssertPromptTextOnlyBody(secondBody, "same steer");
        Assert.Equal(OpenCodeSessionState.Running, session.State);
    }

    [Fact]
    public async Task ActiveRunPromptFollowUpRejectsPendingOperatorStateAndDoesNotPost()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId, [server.CreateUserMessage("msg-active-root", "start work")]);
        server.SetStatus(server.SessionId, new { type = "busy" });
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => session.State == OpenCodeSessionState.Running, TimeSpan.FromSeconds(3));
        server.SetPermissions(session.SessionId, [server.CreateApproval("perm-active", "edit", "call-active", "msg-active-root")]);
        server.PushEvent("permission.asked", new { sessionID = session.SessionId });
        await WaitUntilAsync(() => session.PendingApproval is not null, TimeSpan.FromSeconds(3));

        var before = server.CountRequests($"/session/{session.SessionId}/prompt_async");
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ((IOpenCodeActiveRunPromptSession)session).SubmitActiveRunPromptAsync(new OpenCodePromptSubmission("blocked follow-up", Array.Empty<OpenCodePromptAttachment>())));

        Assert.Contains("follow-up", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(before, server.CountRequests($"/session/{session.SessionId}/prompt_async"));
    }

    [Fact]
    public async Task ExactSessionActiveRunPromptFollowUpPromptPostFailureDoesNotClosePreviousPromptOrPersistTerminalRow()
    {
        var storageRoot = CreateTemporaryDirectory();

        try
        {
            using var server = new FakeOpenCodeServer();
            server.SetMessages(server.SessionId, [server.CreateUserMessage("msg-active-root", "start work")]);
            server.SetStatus(server.SessionId, new { type = "busy" });
            await using var session = await server.CreateSessionAsync(
                storageRoot: storageRoot,
                persistenceOptions: CreateTerminalRowPersistenceOptions(),
                existingSessionId: server.SessionId,
                restoreLatestAutosaveOnStart: false);
            await WaitUntilAsync(() => session.State == OpenCodeSessionState.Running, TimeSpan.FromSeconds(3));
            server.FailNextPrompt();

            await Assert.ThrowsAnyAsync<Exception>(() =>
                ((IOpenCodeActiveRunPromptSession)session).SubmitActiveRunPromptAsync(new OpenCodePromptSubmission("rejected follow-up", Array.Empty<OpenCodePromptAttachment>())));

            Assert.Contains("prompt failed", session.LastError, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(OpenCodeSessionState.Running, session.State);
            Assert.Contains(session.Messages, message => string.Equals(message.Id, "msg-active-root", StringComparison.Ordinal));
            Assert.DoesNotContain(session.Messages, message => message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "rejected follow-up"));
            Assert.DoesNotContain(session.Messages, message => message.Role == OpenCodeMessageRole.Assistant
                && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.IsSynthetic));
            Assert.DoesNotContain(session.Messages, IsRuntimeTerminalPromptMessage);
            Assert.Empty(GetRuntimeTerminalPromptRowFiles(storageRoot));

            server.SetStatus(session.SessionId, new { type = "idle" });
            await InvokeRefreshAllAsync(
                session,
                OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.State,
                CancellationToken.None);

            await WaitUntilAsync(
                () => session.State == OpenCodeSessionState.Ready
                    && session.Messages.Any(message => IsRuntimeTerminalPromptMessage(message, "opencodeavalonia_runtime_prompt_interrupted", "msg-active-root"))
                    && GetRuntimeTerminalPromptRowFiles(storageRoot).Length == 1,
                TimeSpan.FromSeconds(3));

            var interrupted = Assert.Single(session.Messages.Where(message => IsRuntimeTerminalPromptMessage(message, "opencodeavalonia_runtime_prompt_interrupted", "msg-active-root")));
            Assert.Equal("interrupted", interrupted.Metadata.FinishReason);
            Assert.Contains("Previous run did not finish", interrupted.Parts.OfType<OpenCodeTextMessagePart>().Single().Text, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(storageRoot, recursive: true);
        }
    }

    [Fact]
    public async Task ExactSessionOrdinaryPromptPostFailureAfterPriorTurnDoesNotPersistTerminalRowForPriorPrompt()
    {
        var storageRoot = CreateTemporaryDirectory();

        try
        {
            using var server = new FakeOpenCodeServer();
            server.SetMessages(server.SessionId,
            [
                server.CreateUserMessage("msg-prior", "prior prompt"),
                server.CreateAssistantMessage("msg-prior-final", "prior answer", "msg-prior", "stop"),
            ]);
            server.SetStatus(server.SessionId, new { type = "idle" });
            await using var session = await server.CreateSessionAsync(
                storageRoot: storageRoot,
                persistenceOptions: CreateTerminalRowPersistenceOptions(),
                existingSessionId: server.SessionId,
                restoreLatestAutosaveOnStart: false);
            await WaitUntilAsync(() => session.State == OpenCodeSessionState.Ready, TimeSpan.FromSeconds(3));
            server.FailNextPrompt();

            await Assert.ThrowsAnyAsync<Exception>(() =>
                session.SubmitAsync(new OpenCodePromptSubmission("rejected ordinary prompt", Array.Empty<OpenCodePromptAttachment>())));

            Assert.Contains("prompt failed", session.LastError, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(OpenCodeSessionState.Ready, session.State);
            Assert.Contains(session.Messages, message => string.Equals(message.Id, "msg-prior", StringComparison.Ordinal));
            Assert.DoesNotContain(session.Messages, message => message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "rejected ordinary prompt"));
            Assert.DoesNotContain(session.Messages, IsRuntimeTerminalPromptMessage);
            Assert.Empty(GetRuntimeTerminalPromptRowFiles(storageRoot));
        }
        finally
        {
            Directory.Delete(storageRoot, recursive: true);
        }
    }

    [Fact]
    public async Task AcceptedActiveRunPromptFollowUpTerminalFailurePersistsForFollowUpPrompt()
    {
        var storageRoot = CreateTemporaryDirectory();

        try
        {
            using var server = new FakeOpenCodeServer();
            server.SetMessages(server.SessionId, [server.CreateUserMessage("msg-active-root", "start work")]);
            server.SetStatus(server.SessionId, new { type = "busy" });
            await using var session = await server.CreateSessionAsync(
                storageRoot: storageRoot,
                persistenceOptions: CreateTerminalRowPersistenceOptions(),
                restoreLatestAutosaveOnStart: false);
            await WaitUntilAsync(() => session.State == OpenCodeSessionState.Running, TimeSpan.FromSeconds(3));

            await ((IOpenCodeActiveRunPromptSession)session).SubmitActiveRunPromptAsync(new OpenCodePromptSubmission("accepted follow-up", Array.Empty<OpenCodePromptAttachment>()));
            Assert.NotNull(server.LastPromptBodyJson);
            using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
            var followUpPromptMessageId = prompt.RootElement.GetProperty("messageID").GetString();
            Assert.False(string.IsNullOrWhiteSpace(followUpPromptMessageId));
            server.SetStatus(session.SessionId, new { type = "idle" });

            server.PushEvent("session.error", new
            {
                sessionID = session.SessionId,
                error = "Bad Request",
                detail = "follow-up failed",
            });

            await WaitUntilAsync(
                () => session.State == OpenCodeSessionState.Ready
                    && session.Messages.Any(message => IsRuntimeTerminalPromptMessage(message, "opencodeavalonia_runtime_prompt_error", followUpPromptMessageId!))
                    && GetRuntimeTerminalPromptRowFiles(storageRoot).Length == 1,
                TimeSpan.FromSeconds(3));

            Assert.DoesNotContain(session.Messages, message => IsRuntimeTerminalPromptMessage(message, "opencodeavalonia_runtime_prompt_error", "msg-active-root"));
            var terminal = Assert.Single(session.Messages.Where(message => IsRuntimeTerminalPromptMessage(message, "opencodeavalonia_runtime_prompt_error", followUpPromptMessageId!)));
            Assert.StartsWith("oca-runtime-terminal-error-", terminal.Id, StringComparison.Ordinal);
            Assert.Contains("Bad Request", terminal.Parts.OfType<OpenCodeTextMessagePart>().Single().Text, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(storageRoot, recursive: true);
        }
    }

    private static string ReadPromptMessageId(string bodyJson)
    {
        using var body = JsonDocument.Parse(bodyJson);
        return body.RootElement.GetProperty("messageID").GetString() ?? string.Empty;
    }

    private static void AssertPromptTextOnlyBody(string bodyJson, string expectedText)
    {
        using var body = JsonDocument.Parse(bodyJson);
        var part = Assert.Single(body.RootElement.GetProperty("parts").EnumerateArray());
        Assert.Equal("text", part.GetProperty("type").GetString());
        Assert.Equal(expectedText, part.GetProperty("text").GetString());
    }

    [Fact]
    public async Task DiagnosticTraceWindowsRetainCompletedSubmitStreamAndRefreshWithoutRawText()
    {
        const string promptSentinel = "SECRET_PROMPT_TRACE_CANARY";
        const string deltaSentinel = "SECRET_DELTA_TRACE_CANARY";
        const string toolInputSentinel = "SECRET_TOOL_INPUT_TRACE_CANARY";
        const string windowsPathSentinel = "C:\\repo\\secret-trace-canary.txt";
        const string unixPathSentinel = "/tmp/secret-trace-canary.txt";
        const string fileNameSentinel = "secret-trace-canary.txt";
        const string authorizationSentinel = "Authorization: Bearer SECRET_TRACE_TOKEN";
        const string requestBodySentinel = "SECRET_REQUEST_BODY_TRACE_CANARY";
        const string sidecarInternalSentinel = "SECRET_SIDECAR_INTERNAL_TRACE_CANARY";
        const string agentSentinel = "SECRET_AGENT_TRACE_CANARY";
        const string runTargetSentinel = "SECRET_RUN_TARGET_TRACE_CANARY";
        const string providerSentinel = "SECRET_PROVIDER_TRACE_CANARY";
        const string modelSentinel = "SECRET_MODEL_TRACE_CANARY";
        const string stableHashSentinel = "sha256:secret-trace-canary-hash";
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();

        var promptText = string.Join(' ',
            promptSentinel,
            toolInputSentinel,
            windowsPathSentinel,
            unixPathSentinel,
            fileNameSentinel,
            authorizationSentinel,
            requestBodySentinel,
            sidecarInternalSentinel,
            agentSentinel,
            runTargetSentinel,
            providerSentinel,
            modelSentinel,
            stableHashSentinel);
        await ((IOpenCodePromptSubmissionSession)session).SubmitAsync(new OpenCodePromptSubmission(promptText,
            [new OpenCodePromptAttachment($"file:///{fileNameSentinel}", "text/plain", fileNameSentinel)])
        {
            Agent = agentSentinel,
            Model = new OpenCodeModelSelection(providerSentinel, modelSentinel),
            Variant = "SECRET_VARIANT_TRACE_CANARY",
        });
        using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
        Assert.Contains(requestBodySentinel, server.LastPromptBodyJson!, StringComparison.Ordinal);
        Assert.Contains(providerSentinel, server.LastPromptBodyJson!, StringComparison.Ordinal);
        Assert.Contains(modelSentinel, server.LastPromptBodyJson!, StringComparison.Ordinal);
        Assert.Contains(agentSentinel, server.LastPromptBodyJson!, StringComparison.Ordinal);
        Assert.Contains(fileNameSentinel, server.LastPromptBodyJson!, StringComparison.Ordinal);
        var promptMessageId = prompt.RootElement.GetProperty("messageID").GetString();
        Assert.False(string.IsNullOrWhiteSpace(promptMessageId));

        server.SetMessages(session.SessionId,
        [
            server.CreateUserMessage(promptMessageId!, promptSentinel),
            server.CreateAssistantMessage("msg-trace-final", string.Empty, promptMessageId),
        ]);
        server.PushEvent("session.updated", new
        {
            sessionID = session.SessionId,
        });

        await WaitUntilAsync(
            () => session.Messages.Any(message => message.Id == "msg-trace-final"),
            TimeSpan.FromSeconds(3));

        server.PushEvent("message.part.delta", new
        {
            sessionID = session.SessionId,
            messageID = "msg-trace-final",
            partID = "0",
            field = "text",
            delta = deltaSentinel,
            toolInput = toolInputSentinel,
            path = windowsPathSentinel,
            file = fileNameSentinel,
            requestBody = requestBodySentinel,
            sidecar = sidecarInternalSentinel,
            agent = agentSentinel,
            runTarget = runTargetSentinel,
            providerID = providerSentinel,
            modelID = modelSentinel,
            textHash = stableHashSentinel,
        });

        await WaitUntilAsync(
            () => session.ExportDiagnosticTraceWindows().Current?.Counters.StreamingDeltasApplied >= 1,
            TimeSpan.FromSeconds(3));

        server.SetMessages(session.SessionId,
        [
            server.CreateUserMessage(promptMessageId!, promptSentinel),
            server.CreateAssistantMessage("msg-trace-final", deltaSentinel, promptMessageId, "stop"),
        ]);
        server.SetStatus(session.SessionId, new { type = "idle" });
        server.PushEvent("message.updated", new
        {
            sessionID = session.SessionId,
            info = new
            {
                id = "msg-trace-final",
                sessionID = session.SessionId,
            },
        });
        server.PushEvent("session.idle", new
        {
            sessionID = session.SessionId,
        });

        await WaitUntilAsync(
            () => session.ExportDiagnosticTraceWindows().Completed.Count > 0
                  && session.State == OpenCodeSessionState.Ready,
            TimeSpan.FromSeconds(3));

        var trace = session.ExportDiagnosticTraceWindows();
        var window = trace.Completed.Last();
        var json = JsonSerializer.Serialize(window);

        Assert.Equal("completed", window.Status);
        Assert.Equal("submit", window.Trigger);
        Assert.NotNull(window.CompletedAtUtc);
        Assert.NotNull(window.SettledAtUtc);
        Assert.True(window.SettledAtUtc >= window.CompletedAtUtc);
        Assert.True(window.Counters.PromptPostStarts >= 1);
        Assert.True(window.Counters.PromptPostCompletes >= 1);
        Assert.True(window.Counters.SseEventsReceived >= 1);
        Assert.True(window.Counters.StreamingDeltasApplied >= 1);
        Assert.True(window.Counters.RefreshesQueued >= 1);
        Assert.True(window.Counters.RefreshesCompleted >= 1);
        Assert.Equal("delta-streaming", window.Classifications.OutputSource);
        Assert.Equal("applied-visible-growth", window.Classifications.DeltaReceiveState);
        Assert.NotEqual("insufficient", window.Classifications.Limiter);
        Assert.True(window.TextGrowth.AssistantAnswerTextGrew);
        Assert.Contains(deltaSentinel.Length, window.TextGrowth.AssistantAnswerChunkSizes);
        Assert.Contains(window.RefreshSummaries, summary =>
            summary.Sequence > 0
            && summary.RoutePlan == "FinalReconcile"
            && summary.SelectedRoutes.Contains("session.transcript-window", StringComparison.Ordinal)
            && summary.PostMergeAssistantAnswerLength >= summary.LoadedSnapshotAssistantAnswerLength);
        Assert.True(window.RefreshInterference.RefreshCount >= 1);
        Assert.Contains(window.RefreshSummaries, summary => summary.MergeOutcome is "snapshot-current" or "live-text-preserved" or "pending-live-caught-up" or "live-revision-overlap" or "snapshot-replaced-live");
        Assert.Contains(session.ExportDiagnosticSnapshot().Events, entry =>
            entry.Kind == "prompt-post"
            && entry.EventType == "session.prompt_async"
            && entry.Action == "shape"
            && entry.PromptPartCount == 2
            && entry.PromptAttachmentCount == 1
            && entry.PromptModelPresent == true
            && entry.PromptVariantPresent == true
            && entry.PromptAgentPresent == true);
        Assert.Contains(window.Events, entry => entry.Phase == "prompt-post" && entry.Action == "complete");
        Assert.Contains(window.Events, entry => entry.Phase == "stream-delta" && entry.DeltaLength == deltaSentinel.Length);
        Assert.Contains(window.Events, entry => entry.Phase == "refresh" && entry.Action == "complete");
        var finalRefresh = window.Events.Last(entry => entry.Phase == "refresh" && entry.Action == "complete");
        Assert.Contains(window.Events, entry =>
            entry.Sequence > finalRefresh.Sequence
            && entry.Phase == "notify"
            && entry.Action.Contains("Transcript", StringComparison.Ordinal));
        Assert.DoesNotContain(promptSentinel, json, StringComparison.Ordinal);
        Assert.DoesNotContain(deltaSentinel, json, StringComparison.Ordinal);
        Assert.DoesNotContain(toolInputSentinel, json, StringComparison.Ordinal);
        Assert.DoesNotContain(windowsPathSentinel, json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(unixPathSentinel, json, StringComparison.Ordinal);
        Assert.DoesNotContain(fileNameSentinel, json, StringComparison.Ordinal);
        Assert.DoesNotContain(authorizationSentinel, json, StringComparison.Ordinal);
        Assert.DoesNotContain(requestBodySentinel, json, StringComparison.Ordinal);
        Assert.DoesNotContain(sidecarInternalSentinel, json, StringComparison.Ordinal);
        Assert.DoesNotContain(agentSentinel, json, StringComparison.Ordinal);
        Assert.DoesNotContain(runTargetSentinel, json, StringComparison.Ordinal);
        Assert.DoesNotContain(providerSentinel, json, StringComparison.Ordinal);
        Assert.DoesNotContain(modelSentinel, json, StringComparison.Ordinal);
        Assert.DoesNotContain(stableHashSentinel, json, StringComparison.Ordinal);
        Assert.DoesNotContain("providerID", json, StringComparison.Ordinal);
        Assert.DoesNotContain("modelID", json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DiagnosticTraceWindowsCapAndNormalizeSidecarMetadata()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();

        await session.SubmitAsync("metadata cap probe");
        var longEventType = "message." + new string('e', 260) + "\nSECRET_EVENT_TYPE_TAIL";
        var longMessageId = "msg-" + new string('m', 260) + "\nSECRET_MESSAGE_ID_TAIL";
        var longPartId = "part-" + new string('p', 260) + "\nSECRET_PART_ID_TAIL";

        server.PushEvent(longEventType, new
        {
            sessionID = session.SessionId,
            messageID = longMessageId,
            partID = longPartId,
        });

        await WaitUntilAsync(
            () => session.ExportDiagnosticTraceWindows().Current?.Events.Any(entry =>
                entry.EventType is not null && entry.EventType.StartsWith("message.", StringComparison.Ordinal)) == true,
            TimeSpan.FromSeconds(3));

        var traceEvent = session.ExportDiagnosticTraceWindows().Current!.Events.Last(entry =>
            entry.EventType is not null && entry.EventType.StartsWith("message.", StringComparison.Ordinal));
        var diagnosticEvent = session.ExportDiagnosticSnapshot(includeRawPayload: true).Events.Last(entry =>
            entry.EventType is not null && entry.EventType.StartsWith("message.", StringComparison.Ordinal));

        AssertMetadataCappedAndNormalized(traceEvent.EventType);
        AssertMetadataCappedAndNormalized(traceEvent.MessageId);
        AssertMetadataCappedAndNormalized(traceEvent.PartId);
        AssertMetadataCappedAndNormalized(diagnosticEvent.EventType);
        AssertMetadataCappedAndNormalized(diagnosticEvent.MessageId);
        AssertMetadataCappedAndNormalized(diagnosticEvent.PartId);
        Assert.DoesNotContain("SECRET_EVENT_TYPE_TAIL", JsonSerializer.Serialize(traceEvent), StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET_MESSAGE_ID_TAIL", JsonSerializer.Serialize(traceEvent), StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET_PART_ID_TAIL", JsonSerializer.Serialize(traceEvent), StringComparison.Ordinal);
    }

    [Fact]
    public async Task DiagnosticTraceWindowsBoundAssistantAnswerChunkSizesWithOverflowCount()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();

        await session.SubmitAsync("chunk cap probe");
        for (var index = 0; index < 100; index++)
        {
            InvokeRecordDiagnosticSnapshotSseTextGrowth(session, assistantDelta: 1, reasoningDelta: 0);
        }

        var window = session.ExportDiagnosticTraceWindows().Current;

        Assert.NotNull(window);
        Assert.Equal(80, window!.TextGrowth.AssistantAnswerChunkSizes.Count);
        Assert.Equal(20, window.TextGrowth.DroppedAssistantAnswerChunkSizeCount);
        Assert.All(window.TextGrowth.AssistantAnswerChunkSizes, size => Assert.Equal(1, size));
    }

    [Fact]
    public async Task DiagnosticTraceDeltaReceiveStateUsesAggregatesWhenRawEventsDrop()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        InvokeStartDiagnosticTraceWindow(session, "submit");

        InvokeRecordDiagnosticTraceEvent(session, "stream-delta", "applied", eventType: "message.part.delta", deltaLength: 12, applied: true);

        for (var index = 0; index < 300; index++)
        {
            InvokeRecordDiagnosticTraceEvent(session, "sse", "received", eventType: "session.status");
        }

        var window = session.ExportDiagnosticTraceWindows().Current;

        Assert.NotNull(window);
        Assert.True(window!.DroppedEventCount > 0);
        Assert.Equal("applied-visible-growth", window.Classifications.DeltaReceiveState);
        Assert.Equal("delta-streaming", window.Classifications.OutputSource);
        Assert.Equal(1, window.StreamingDeltas.AppliedCount);
        Assert.Equal(300, window.SseReceive.RawEventsRead);
        Assert.Contains(window.SseReceive.EventTypeSummaries, summary => summary.EventType == "session.status" && summary.Action == "received" && summary.Count == 300);
    }

    [Fact]
    public async Task DiagnosticEventLossTreeUsesUpstreamAggregateSummariesWhenRawEventsOverflow()
    {
        await using var session = CreateUninitializedSessionWithCredentials(
            OpenCodeSidecarConnectionCredentials.CreateForTesting("opencodeavalonia", "test-password"));
        const string correlation = "ocav-999999999999999999999999";

        InvokeStartDiagnosticTraceWindow(session, "submit", correlation);
        InvokeRecordUpstreamStreamDiagnosticsSnapshot(
            session,
            correlation,
            dropped: 500,
            overflow: true,
            stageSummaries:
            [
                new { stage = "provider.stream", action = "chunk", eventType = "text-delta", shape = "text-delta", correlation, match = true, count = 4, minLength = 4, maxLength = 8, lengthTotal = 20, firstRelativeMs = 1, lastRelativeMs = 8, minRelativeMs = 1, maxRelativeMs = 8 },
                new { stage = "processor.delta", action = "updated", eventType = "text-delta", shape = "text-delta", correlation, match = true, count = 4, minLength = 4, maxLength = 8, lengthTotal = 20, firstRelativeMs = 2, lastRelativeMs = 9, minRelativeMs = 2, maxRelativeMs = 9 },
                new { stage = "session.updatePartDelta", action = "returned", eventType = "message.part.delta", shape = "bus-payload", correlation, match = true, count = 4, firstRelativeMs = 3, lastRelativeMs = 10, minRelativeMs = 3, maxRelativeMs = 10 },
                new { stage = "bus.publish", action = "published", eventType = "message.part.delta", shape = "bus-payload", correlation, match = true, count = 4, firstRelativeMs = 4, lastRelativeMs = 11, minRelativeMs = 4, maxRelativeMs = 11 },
                new { stage = "global.bus", action = "emit", eventType = "message.part.delta", shape = "global-envelope", correlation, match = true, count = 4, firstRelativeMs = 5, lastRelativeMs = 12, minRelativeMs = 5, maxRelativeMs = 12 },
                new { stage = "route.event", action = "write", eventType = "message.part.delta", shape = "bus-payload", routeMode = "instance-event-filtered", correlation, match = true, count = 4, firstRelativeMs = 6, lastRelativeMs = 13, minRelativeMs = 6, maxRelativeMs = 13 },
            ],
            events:
            [
                new { seq = 999, relativeMs = 999, stage = "route.event", action = "disconnect", correlation },
            ]);

        var window = session.ExportDiagnosticTraceWindows().Current;

        Assert.NotNull(window);
        Assert.True(window!.UpstreamChain.Overflow);
        Assert.Equal(500, window.UpstreamChain.DroppedEventCount);
        Assert.False(window.UpstreamChain.StageSummaryOverflow);
        Assert.True(window.UpstreamChain.CorrelationMatched);
        Assert.Contains(window.UpstreamChain.StageSummaries, summary => summary.Stage == "provider.stream" && summary.Count == 4 && summary.MaxLength == 8);
        Assert.Equal("runtime-receive-missing", window.EventLossTree.Classification);
        Assert.Equal("runtime.receive", window.EventLossTree.FirstMissingStage);
    }

    [Fact]
    public async Task DiagnosticRefreshSummaryRecordsCancellationWhileWaitingForRefreshLock()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        InvokeStartDiagnosticTraceWindow(session, "submit");
        var refreshLock = GetRefreshLock(session);
        await refreshLock.WaitAsync();
        try
        {
            using var cancellation = new CancellationTokenSource();
            await cancellation.CancelAsync();
            await Assert.ThrowsAsync<OperationCanceledException>(() =>
                InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.Transcript, cancellation.Token));
        }
        finally
        {
            refreshLock.Release();
        }

        var window = session.ExportDiagnosticTraceWindows().Current;

        Assert.NotNull(window);
        Assert.Contains(window!.RefreshSummaries, summary => summary.Status == "cancelled");
        Assert.Contains(window.Events, entry => entry.Phase == "refresh" && entry.Action == "cancelled");
    }

    [Fact]
    public async Task DiagnosticTraceWindowsHardTimeoutSettlesNoisyCompletedWindow()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();

        await session.SubmitAsync("hard timeout probe");
        using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
        var promptMessageId = prompt.RootElement.GetProperty("messageID").GetString();
        Assert.False(string.IsNullOrWhiteSpace(promptMessageId));
        server.SetMessages(session.SessionId,
        [
            server.CreateUserMessage(promptMessageId!, "hard timeout probe"),
            server.CreateAssistantMessage("msg-hard-timeout", "done", promptMessageId, "stop"),
        ]);
        server.SetStatus(session.SessionId, new { type = "idle" });
        server.PushEvent("session.updated", new { sessionID = session.SessionId });
        server.PushEvent("session.idle", new { sessionID = session.SessionId });

        await WaitUntilAsync(
            () => session.ExportDiagnosticTraceWindows().Current?.CompletedAtUtc is not null,
            TimeSpan.FromSeconds(3));

        while (session.ExportDiagnosticTraceWindows().Completed.Count == 0)
        {
            InvokeRecordDiagnosticTraceEvent(session, "notify", "late-terminal-noise");
            await Task.Delay(50);
        }

        var window = session.ExportDiagnosticTraceWindows().Completed.Last();
        Assert.Equal("completed", window.Status);
        Assert.NotNull(window.SettledAtUtc);
        Assert.Contains(window.Events, entry => entry.Phase == "notify" && entry.Action == "late-terminal-noise");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DiagnosticTraceWindowsRetainCompletedWindowWhenNextSubmitStartsAfterSettleInterval(bool keepNoisyUntilHardTimeout)
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();

        await session.SubmitAsync("first trace submit");
        using var firstPrompt = JsonDocument.Parse(server.LastPromptBodyJson!);
        var firstPromptMessageId = firstPrompt.RootElement.GetProperty("messageID").GetString();
        Assert.False(string.IsNullOrWhiteSpace(firstPromptMessageId));
        server.SetMessages(session.SessionId,
        [
            server.CreateUserMessage(firstPromptMessageId!, "first trace submit"),
            server.CreateAssistantMessage("msg-first-trace-submit", "done", firstPromptMessageId, "stop"),
        ]);
        server.SetStatus(session.SessionId, new { type = "idle" });
        server.PushEvent("session.updated", new { sessionID = session.SessionId });
        server.PushEvent("session.idle", new { sessionID = session.SessionId });

        await WaitUntilAsync(
            () => session.State == OpenCodeSessionState.Ready
                  && session.Messages.Any(message => message.Id == "msg-first-trace-submit"),
            TimeSpan.FromSeconds(3));

        if (keepNoisyUntilHardTimeout)
        {
            var deadline = DateTimeOffset.UtcNow + TimeSpan.FromMilliseconds(850);
            do
            {
                InvokeRecordDiagnosticTraceEvent(session, "notify", "late-terminal-noise");
                await Task.Delay(50);
            }
            while (DateTimeOffset.UtcNow < deadline);
        }
        else
        {
            await Task.Delay(150);
        }

        await session.SubmitAsync("second trace submit");

        var trace = session.ExportDiagnosticTraceWindows();
        var firstWindow = Assert.Single(trace.Completed);
        Assert.Equal("completed", firstWindow.Status);
        Assert.Equal("submit", firstWindow.Trigger);
        Assert.NotNull(firstWindow.CompletedAtUtc);
        Assert.NotNull(firstWindow.SettledAtUtc);
        Assert.Contains(firstWindow.Events, entry => entry.Phase == "refresh" && entry.Action == "complete");
        Assert.DoesNotContain(firstWindow.Events, entry => entry.Phase == "window" && entry.Status == "superseded");

        Assert.NotNull(trace.Current);
        Assert.Equal("current", trace.Current.Status);
        Assert.Equal("submit", trace.Current.Trigger);
        Assert.True(trace.Current.Sequence > firstWindow.Sequence);
    }

    [Fact]
    public async Task DiagnosticTraceWindowsEvictOldCompletedWindowsWithDropCounter()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();

        for (var index = 0; index < 7; index++)
        {
            await session.SubmitAsync($"retention prompt {index.ToString(CultureInfo.InvariantCulture)}");
            using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
            var promptMessageId = prompt.RootElement.GetProperty("messageID").GetString();
            Assert.False(string.IsNullOrWhiteSpace(promptMessageId));
            server.SetMessages(session.SessionId,
            [
                server.CreateUserMessage(promptMessageId!, $"retention prompt {index.ToString(CultureInfo.InvariantCulture)}"),
                server.CreateAssistantMessage($"msg-retention-{index.ToString(CultureInfo.InvariantCulture)}", "done", promptMessageId, "stop"),
            ]);
            server.SetStatus(session.SessionId, new { type = "idle" });
            await InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.Transcript, CancellationToken.None);
            server.PushEvent("session.idle", new
            {
                sessionID = session.SessionId,
            });

            var expectedRetainedCount = Math.Min(index + 1, 5);
            var expectedDroppedCount = Math.Max(0, index - 4);
            await WaitUntilAsync(
                () => session.ExportDiagnosticTraceWindows() is { } trace
                      && trace.Completed.Count == expectedRetainedCount
                      && trace.DroppedWindowCount == expectedDroppedCount
                      && session.State == OpenCodeSessionState.Ready,
                TimeSpan.FromSeconds(3));
        }

        var trace = session.ExportDiagnosticTraceWindows();
        Assert.Equal(5, trace.RetentionLimit);
        Assert.Equal(5, trace.Completed.Count);
        Assert.Equal(2, trace.DroppedWindowCount);
        Assert.All(trace.Completed, window => Assert.True(window.Sequence >= 3));
    }

    [Fact]
    public async Task DiagnosticsRecordRejectedStreamingDeltaReasonWithoutRawText()
    {
        const string deltaSentinel = "SECRET_RAW_DELTA_TEXT_REJECTED";
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-user", "stream"),
            server.CreateAssistantMessage("msg-stream", string.Empty, "msg-user"),
        ]);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(
            () => session.Messages.Any(message => message.Id == "msg-stream"),
            TimeSpan.FromSeconds(3));

        server.PushEvent("message.part.delta", new
        {
            sessionID = session.SessionId,
            messageID = "msg-stream",
            partID = "missing-part",
            field = "text",
            delta = deltaSentinel,
        });

        await WaitUntilAsync(
            () => session.ExportDiagnosticSnapshot().Events.Any(entry =>
                entry.Kind == "stream-delta" && entry.Action == "rejected" && entry.DeltaRejectReason == "part-not-found"),
            TimeSpan.FromSeconds(3));

        var snapshot = session.ExportDiagnosticSnapshot(includeRawPayload: true);
        Assert.All(snapshot.Events, entry => Assert.DoesNotContain(deltaSentinel, entry.RawPayload ?? string.Empty, StringComparison.Ordinal));
        Assert.Contains(snapshot.Events, entry =>
            entry.Kind == "sse"
            && entry.EventType == "message.part.delta"
            && entry.SessionMatched == true
            && entry.Action == "received"
            && entry.RawPayload is null);

        var entry = Assert.Single(snapshot.Events.Where(entry =>
            entry.Kind == "stream-delta" && entry.Action == "rejected" && entry.DeltaRejectReason == "part-not-found"));
        Assert.Equal("message.part.delta", entry.EventType);
        Assert.Equal("msg-stream", entry.MessageId);
        Assert.Equal("missing-part", entry.PartId);
        Assert.Equal(deltaSentinel.Length, entry.DeltaLength);
        Assert.False(entry.DeltaApplied);
        Assert.False(entry.TranscriptNotifyEmitted);
        Assert.NotNull(entry.PendingStreamingCharactersBefore);
        Assert.NotNull(entry.PendingStreamingCharactersAfter);
        Assert.Null(entry.RawPayload);
    }

    [Fact]
    public async Task PerSessionEventStreamFailureRedactsCredentialsFromReasonPhrase()
    {
        var credentials = OpenCodeSidecarConnectionCredentials.CreateForTesting(
            "opencodeavalonia",
            "event-secret/with+symbols=");
        var encodedAuthorization = LowercasePercentHex(Uri.EscapeDataString(credentials.Authorization.ToString()));
        var formAuthorization = "Basic+" + LowercasePercentHex(Uri.EscapeDataString(credentials.Authorization.Parameter!));
        var reasonPhrase = $"Unauthorized {credentials.Password} {credentials.Authorization} {credentials.Authorization.Parameter} {encodedAuthorization} {formAuthorization}";
        using var client = new HttpClient(new FixedResponseHandler(new HttpResponseMessage(HttpStatusCode.Unauthorized)
        {
            ReasonPhrase = reasonPhrase,
        }))
        {
            BaseAddress = new Uri("http://localhost"),
        };
        await using var session = CreateUninitializedSessionWithCredentials(credentials, client);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/event");

        var method = typeof(OpenCodeRuntimeSession).GetMethod(
            "SendEventStreamRequestAsync",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(method);
        var task = (Task<HttpResponseMessage>)method!.Invoke(session, new object?[] { request, CancellationToken.None })!;

        var exception = await Assert.ThrowsAsync<HttpRequestException>(() => task);

        Assert.Contains("401", exception.Message, StringComparison.Ordinal);
        AssertRedactedCredentials(exception.Message, credentials, encodedAuthorization, formAuthorization);
    }

    [Fact]
    public async Task RuntimeSessionNormalizesAndUpdatesSessionTitle()
    {
        using var server = new FakeOpenCodeServer();
        server.SetSessionTitle("New session - 2026-04-24T18:30:00.000Z");
        await using var session = await server.CreateSessionAsync();

        Assert.Equal("New session", session.Title);

        server.SetSessionTitle("Investigate Header Sync");
        server.PushEvent("session.updated", new
        {
            sessionID = session.SessionId,
            info = new
            {
                id = session.SessionId,
                title = "Investigate Header Sync",
            },
        });

        await WaitUntilAsync(
            () => session.Title == "Investigate Header Sync",
            TimeSpan.FromSeconds(3));
    }

    [Fact]
    public async Task RuntimePreservesAssistantTopLevelVariantInMessageMetadata()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            new
            {
                info = new
                {
                    id = "msg-final",
                    role = "assistant",
                    parentID = "msg-user",
                    finish = "stop",
                    agent = "build",
                    providerID = "openai",
                    modelID = "gpt-5.5",
                    variant = "low",
                    time = new
                    {
                        created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                    },
                },
                parts = new object[]
                {
                    new
                    {
                        type = "text",
                        text = "done",
                    },
                },
            },
        ]);

        await using var session = await server.CreateSessionAsync();

        var message = Assert.Single(session.Messages);
        Assert.Equal("build", message.Metadata.Agent);
        Assert.Equal("openai", message.Metadata.Model?.ProviderId);
        Assert.Equal("gpt-5.5", message.Metadata.Model?.ModelId);
        Assert.Equal("low", message.Metadata.Model?.Variant);
        Assert.Equal("stop", message.Metadata.FinishReason);
    }

    [Fact]
    public async Task RuntimePreservesAssistantCompletedTimeInMessageMetadata()
    {
        var completedAt = DateTimeOffset.Parse("2026-05-28T12:34:56Z", CultureInfo.InvariantCulture);
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            new
            {
                info = new
                {
                    id = "msg-completed",
                    role = "assistant",
                    parentID = "msg-user",
                    agent = "build",
                    time = new
                    {
                        created = completedAt.AddSeconds(-5).ToUnixTimeMilliseconds(),
                        completed = completedAt.ToUnixTimeMilliseconds(),
                    },
                },
                parts = new object[]
                {
                    new
                    {
                        type = "text",
                        text = "done",
                    },
                },
            },
        ]);

        await using var session = await server.CreateSessionAsync();

        var message = Assert.Single(session.Messages);
        Assert.Null(message.Metadata.FinishReason);
        Assert.NotNull(message.Metadata.CompletedAt);
        Assert.Equal(completedAt.ToUnixTimeMilliseconds(), message.Metadata.CompletedAt!.Value.ToUnixTimeMilliseconds());
    }

    [Fact]
    public async Task RuntimePreservesAssistantNestedModelShapeInMessageMetadata()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            new
            {
                info = new
                {
                    id = "msg-final",
                    role = "assistant",
                    parentID = "msg-user",
                    finish = "stop",
                    agent = "build",
                    model = new
                    {
                        id = "gpt-5.5",
                        providerID = "openai",
                        variant = "low",
                    },
                    time = new
                    {
                        created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                    },
                },
                parts = new object[]
                {
                    new
                    {
                        type = "text",
                        text = "done",
                    },
                },
            },
        ]);

        await using var session = await server.CreateSessionAsync();

        var message = Assert.Single(session.Messages);
        Assert.Equal("build", message.Metadata.Agent);
        Assert.Equal("openai", message.Metadata.Model?.ProviderId);
        Assert.Equal("gpt-5.5", message.Metadata.Model?.ModelId);
        Assert.Equal("low", message.Metadata.Model?.Variant);
        Assert.Equal("stop", message.Metadata.FinishReason);
    }

    [Fact]
    public async Task RuntimeSessionPassesConfiguredTitleToUpstreamCreate()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync(sessionTitle: "Pinned Host Title");

        Assert.Equal("Pinned Host Title", session.Title);
        Assert.NotNull(server.LastCreateSessionBodyJson);
        using var body = JsonDocument.Parse(server.LastCreateSessionBodyJson!);
        Assert.Equal("Pinned Host Title", body.RootElement.GetProperty("title").GetString());
    }

    [Fact]
    public async Task RuntimeMessageActionsExposeRetryOnlyOnLatestVisibleUserMessage()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-001", "first prompt"),
            server.CreateAssistantMessage("msg-002", "first answer"),
            server.CreateUserMessage("msg-003", "latest prompt"),
            server.CreateAssistantMessage("msg-004", "latest answer"),
        ]);

        await using var session = await server.CreateSessionAsync();

        Assert.False(session.Messages[0].AvailableActions.HasFlag(OpenCodeMessageActionAvailability.Retry));
        Assert.False(session.Messages[1].AvailableActions.HasFlag(OpenCodeMessageActionAvailability.Retry));
        Assert.True(session.Messages[2].AvailableActions.HasFlag(OpenCodeMessageActionAvailability.Retry));
        Assert.False(session.Messages[3].AvailableActions.HasFlag(OpenCodeMessageActionAvailability.Retry));
    }

    [Fact]
    public async Task NewConversationStartupInitializesRuntimeWithoutCreatingBlankSession()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync(createSessionOnStart: false);

        Assert.Equal(string.Empty, session.SessionId);
        Assert.Equal(0, server.CreateSessionRequestCount);
        Assert.Equal(OpenCodeSessionState.Ready, session.State);
        Assert.Equal("Runtime ready", session.StatusText);
        Assert.True(session.Capabilities.SupportsAgentSelection);
        Assert.True(session.Capabilities.SupportsSlashCommands);
        Assert.True(session.Capabilities.SupportsShellCommands);
        Assert.False(session.Capabilities.SupportsRuntimeActions);
        Assert.Empty(session.Capabilities.RuntimeActions);
    }

    [Fact]
    public void RuntimePromptMessageIdsMatchUpstreamAscendingIdentifierShape()
    {
        var first = OpenCodeRuntimeSession.CreateUpstreamMessageId();
        var second = OpenCodeRuntimeSession.CreateUpstreamMessageId();

        Assert.Matches("^msg_[0-9a-f]{12}[0-9A-Za-z]{14}$", first);
        Assert.Matches("^msg_[0-9a-f]{12}[0-9A-Za-z]{14}$", second);
        Assert.True(string.CompareOrdinal(first, second) < 0, $"Expected '{first}' to sort before '{second}'.");
    }

    [Fact]
    public async Task FirstPromptCreatesSessionAndUsesPromptAsyncRoute()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync(createSessionOnStart: false);

        await session.SubmitAsync("hello from lazy session");

        Assert.Equal(server.SessionId, session.SessionId);
        Assert.Equal(1, server.CreateSessionRequestCount);
        Assert.NotNull(server.LastPromptBodyJson);
        using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
        Assert.Matches("^msg_[0-9a-f]{12}[0-9A-Za-z]{14}$", prompt.RootElement.GetProperty("messageID").GetString());
        Assert.Equal("hello from lazy session", prompt.RootElement.GetProperty("parts")[0].GetProperty("text").GetString());
    }

    [Fact]
    public async Task SubmittedPromptAppearsBeforePromptAsyncReturns()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var gate = server.DelayNextPromptAsyncRequest();

        var submitTask = session.SubmitAsync("show immediately");
        try
        {
            await WaitUntilAsync(
                () => session.Messages.Any(message =>
                    message.Role == OpenCodeMessageRole.User
                    && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "show immediately")),
                TimeSpan.FromSeconds(3));
            Assert.False(submitTask.IsCompleted);
        }
        finally
        {
            gate.Release();
        }

        await submitTask;
    }

    [Fact]
    public async Task SubmittedPromptTranscriptNotificationPrecedesSubmittingStateNotification()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var gate = server.DelayNextPromptAsyncRequest();
        const string promptText = "notification ordered prompt";
        var sawTranscriptWithPrompt = false;
        var sawStateAfterPrompt = false;
        var sawSubmittingStateBeforePrompt = false;

        session.Changed += (_, args) =>
        {
            var hasPrompt = session.Messages.Any(message =>
                message.Role == OpenCodeMessageRole.User
                && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => string.Equals(part.Text, promptText, StringComparison.Ordinal)));
            if (args.HasChange(OpenCodeSessionChangeKind.Transcript) && hasPrompt)
            {
                sawTranscriptWithPrompt = true;
            }

            if (!args.HasChange(OpenCodeSessionChangeKind.State))
            {
                return;
            }

            if (hasPrompt)
            {
                sawStateAfterPrompt = true;
            }

            if (session.State == OpenCodeSessionState.Running
                && string.Equals(session.StatusText, "Submitting prompt...", StringComparison.Ordinal))
            {
                sawSubmittingStateBeforePrompt |= !hasPrompt;
            }
        };

        var submitTask = session.SubmitAsync(promptText);
        try
        {
            await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));

            await WaitUntilAsync(
                () => sawTranscriptWithPrompt && sawStateAfterPrompt,
                TimeSpan.FromSeconds(3));

            Assert.True(sawTranscriptWithPrompt, "The optimistic submitted prompt should be visible in the transcript notification before the prompt request is released.");
            Assert.True(sawStateAfterPrompt, "The submit path should notify state no earlier than the submitted prompt becoming visible.");
            Assert.False(sawSubmittingStateBeforePrompt, "The runtime must not notify Submitting prompt... before the submitted prompt row is visible.");
        }
        finally
        {
            gate.Release();
        }

        await submitTask;
    }

    [Fact]
    public async Task SubmittedPromptSubmittingStatusSurvivesQueuedRefreshWhilePromptPostIsPending()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var gate = server.DelayNextPromptAsyncRequest();

        var submitTask = session.SubmitAsync("stay submitting during queued refresh");
        try
        {
            await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));
            server.SetStatus(session.SessionId, new { type = "idle" });
            await InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.Transcript, CancellationToken.None);

            Assert.False(submitTask.IsCompleted);
            Assert.Equal(OpenCodeSessionState.Running, session.State);
            Assert.Equal("Submitting prompt...", session.StatusText);
            Assert.Contains(session.Messages, message =>
                message.Role == OpenCodeMessageRole.User
                && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "stay submitting during queued refresh"));
        }
        finally
        {
            gate.Release();
        }

        await submitTask;
    }

    [Fact]
    public async Task RefreshLoopReleasesWorkerSlotBeforeIdleExit()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var refreshTaskField = typeof(OpenCodeRuntimeSession).GetField(
            "_refreshTask",
            BindingFlags.Instance | BindingFlags.NonPublic);
        var refreshLoop = typeof(OpenCodeRuntimeSession).GetMethod(
            "RefreshLoopAsync",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(refreshTaskField);
        Assert.NotNull(refreshLoop);
        refreshTaskField!.SetValue(session, Task.CompletedTask);

        var invocation = Assert.IsAssignableFrom<Task>(refreshLoop!.Invoke(session, [CancellationToken.None]));
        await invocation;

        Assert.Null(refreshTaskField.GetValue(session));
    }

    [Fact]
    public async Task SubmittedPromptAssistantTailPublishesWorkingStateBeforeRefresh()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var gate = server.DelayNextPromptAsyncRequest();

        var submitTask = session.SubmitAsync("advance when assistant opens");
        try
        {
            await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.NotNull(server.LastPromptBodyJson);
            using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
            var promptMessageId = prompt.RootElement.GetProperty("messageID").GetString();
            Assert.False(string.IsNullOrWhiteSpace(promptMessageId));

            server.PushEvent("message.updated", new
            {
                sessionID = session.SessionId,
                info = new
                {
                    id = "msg-assistant-tail",
                    role = "assistant",
                    parentID = promptMessageId,
                    time = new
                    {
                        created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                    },
                },
            });

            await WaitUntilAsync(
                () => session.State == OpenCodeSessionState.Running
                      && session.StatusText == "Working"
                      && session.Messages.Any(message => message.Id == "msg-assistant-tail"),
                TimeSpan.FromSeconds(3));

            Assert.False(submitTask.IsCompleted);
        }
        finally
        {
            gate.Release();
        }

        await submitTask;
    }

    [Fact]
    public async Task SubmittedPromptFileOnlyPromptStaysSubmittingWhilePromptPostIsPending()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var gate = server.DelayNextPromptAsyncRequest();
        var attachment = new OpenCodePromptAttachment("file:///repo/notes.txt", "text/plain", "notes.txt");

        var submitTask = ((IOpenCodePromptSubmissionSession)session).SubmitAsync(new OpenCodePromptSubmission(string.Empty, [attachment]));
        try
        {
            await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));
            server.SetStatus(session.SessionId, new { type = "idle" });
            await InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.Transcript, CancellationToken.None);

            Assert.False(submitTask.IsCompleted);
            Assert.Equal(OpenCodeSessionState.Running, session.State);
            Assert.Equal("Submitting prompt...", session.StatusText);
            Assert.Contains(session.Messages, message =>
                message.Role == OpenCodeMessageRole.User
                && message.Parts.OfType<OpenCodeFileMessagePart>().Any(part => part.FileName == "notes.txt"));
        }
        finally
        {
            gate.Release();
        }

        await submitTask;
    }

    [Fact]
    public async Task FailedPromptAsyncRollsBackUnacceptedOptimisticPrompt()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        server.FailNextPrompt();
        var gate = server.DelayNextPromptAsyncRequest();

        var submitTask = session.SubmitAsync("rollback me");
        await WaitUntilAsync(
            () => session.Messages.Any(message =>
                message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "rollback me")),
            TimeSpan.FromSeconds(3));

        gate.Release();
        await Assert.ThrowsAnyAsync<Exception>(async () => await submitTask);
        await WaitUntilAsync(
            () => session.Messages.All(message =>
                message.Parts.OfType<OpenCodeTextMessagePart>().All(part => part.Text != "rollback me")),
            TimeSpan.FromSeconds(3));
    }

    [Fact]
    public async Task AcceptedSameIdMessageSurvivesFailedPromptAsyncWithoutDuplicate()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        server.FailNextPrompt();
        var gate = server.DelayNextPromptAsyncRequest();
        const string authoritativeText = "accepted by authoritative stream";

        var submitTask = session.SubmitAsync("accepted by stream");
        try
        {
            await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.NotNull(server.LastPromptBodyJson);
            using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
            var promptMessageId = prompt.RootElement.GetProperty("messageID").GetString();
            Assert.False(string.IsNullOrWhiteSpace(promptMessageId));
            await WaitUntilAsync(
                () => session.Messages.Any(message =>
                    string.Equals(message.Id, promptMessageId, StringComparison.Ordinal)
                    && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "accepted by stream")),
                TimeSpan.FromSeconds(3));

            server.PushEvent("message.updated", new
            {
                sessionID = session.SessionId,
                info = new
                {
                    id = promptMessageId,
                    role = "user",
                    time = new
                    {
                        created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                    },
                },
            });
            server.PushEvent("message.part.updated", new
            {
                sessionID = session.SessionId,
                part = new
                {
                    id = "part-10",
                    messageID = promptMessageId,
                    type = "text",
                    text = authoritativeText,
                },
            });

            await WaitUntilAsync(
                () => session.Messages.Count(message => string.Equals(message.Id, promptMessageId, StringComparison.Ordinal)) == 1
                    && session.Messages.Any(message =>
                        string.Equals(message.Id, promptMessageId, StringComparison.Ordinal)
                        && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == authoritativeText)),
                TimeSpan.FromSeconds(3));
            gate.Release();
            await Assert.ThrowsAnyAsync<Exception>(async () => await submitTask);

            await WaitUntilAsync(
                () => !string.Equals(session.StatusText, "Submitting prompt...", StringComparison.Ordinal),
                TimeSpan.FromSeconds(3));
            Assert.Equal(OpenCodeSessionState.Ready, session.State);
            Assert.Equal("Ready", session.StatusText);
            Assert.Single(session.Messages.Where(message => string.Equals(message.Id, promptMessageId, StringComparison.Ordinal)));
            Assert.Contains(session.Messages, message =>
                string.Equals(message.Id, promptMessageId, StringComparison.Ordinal)
                && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == authoritativeText));
            Assert.Contains(session.Messages, message =>
                message.Role == OpenCodeMessageRole.Assistant
                && string.Equals(message.Metadata.FinishReason, "error", StringComparison.Ordinal)
                && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Metadata.TryGetValue("source", out var source)
                    && string.Equals(source, "opencodeavalonia_runtime_prompt_error", StringComparison.Ordinal)));
        }
        finally
        {
            gate.Release();
        }
    }

    [Fact]
    public async Task AcceptedPromptSessionErrorAddsSanitizedTerminalErrorAndUnblocksSubmission()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var errorChanges = 0;
        session.Changed += (_, args) =>
        {
            if (args.Kind.HasFlag(OpenCodeSessionChangeKind.Error))
            {
                errorChanges++;
            }
        };

        await session.SubmitAsync("use unsupported model");
        Assert.NotNull(server.LastPromptBodyJson);
        using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
        var promptMessageId = prompt.RootElement.GetProperty("messageID").GetString();
        Assert.False(string.IsNullOrWhiteSpace(promptMessageId));
        server.SetStatus(session.SessionId, new { type = "idle" });

        server.PushEvent("session.error", new
        {
            sessionID = session.SessionId,
            error = "Bad Request",
            detail = "The 'gpt-5.5-pro' model is not supported when using Codex with a ChatGPT account. Authorization: Bearer SECRET_token api_key=SECRET_key",
        });

        await WaitUntilAsync(
            () => session.State == OpenCodeSessionState.Ready
                && session.Messages.Any(message => message.Role == OpenCodeMessageRole.Assistant
                    && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Metadata.TryGetValue("source", out var source)
                        && string.Equals(source, "opencodeavalonia_runtime_prompt_error", StringComparison.Ordinal))),
            TimeSpan.FromSeconds(3));

        Assert.True(errorChanges > 0);
        Assert.Equal("Ready", session.StatusText);
        Assert.Contains("Bad Request", session.LastError, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET_token", session.LastError, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET_key", session.LastError, StringComparison.Ordinal);
        Assert.DoesNotContain("Bearer SECRET", session.LastError, StringComparison.Ordinal);
        Assert.Contains(session.Messages, message =>
            string.Equals(message.Id, promptMessageId, StringComparison.Ordinal)
            && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "use unsupported model"));
        var terminal = Assert.Single(session.Messages.Where(message => message.Role == OpenCodeMessageRole.Assistant
            && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Metadata.TryGetValue("source", out var source)
                && string.Equals(source, "opencodeavalonia_runtime_prompt_error", StringComparison.Ordinal))));
        var terminalText = terminal.Parts.OfType<OpenCodeTextMessagePart>().Single().Text;
        Assert.Contains("gpt-5.5-pro", terminalText, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET_token", terminalText, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET_key", terminalText, StringComparison.Ordinal);
        Assert.Equal("error", terminal.Metadata.FinishReason);

        await session.SubmitAsync("next prompt after error");
        Assert.Contains(session.Messages, message => message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "next prompt after error"));
    }

    [Fact]
    public async Task ReattachedIdleUnfinishedLatestUserTurnAddsNeutralInterruptedRowAndUnblocksSubmission()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId, [server.CreateUserMessage("msg-stale-user", "unfinished before restart")]);
        server.SetStatus(server.SessionId, new { type = "idle" });

        await using var session = await server.CreateSessionAsync(existingSessionId: server.SessionId);

        await WaitUntilAsync(
            () => session.State == OpenCodeSessionState.Ready
                && session.Messages.Any(message => message.Role == OpenCodeMessageRole.Assistant
                    && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Metadata.TryGetValue("source", out var source)
                        && string.Equals(source, "opencodeavalonia_runtime_prompt_interrupted", StringComparison.Ordinal))),
            TimeSpan.FromSeconds(3));

        Assert.Null(session.LastError);
        Assert.Equal("Ready", session.StatusText);
        Assert.Contains(session.Messages, message =>
            message.Role == OpenCodeMessageRole.User
            && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "unfinished before restart"));
        var interrupted = Assert.Single(session.Messages.Where(message => message.Role == OpenCodeMessageRole.Assistant
            && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Metadata.TryGetValue("source", out var source)
                && string.Equals(source, "opencodeavalonia_runtime_prompt_interrupted", StringComparison.Ordinal))));
        Assert.Equal("interrupted", interrupted.Metadata.FinishReason);
        Assert.Contains("Previous run did not finish", interrupted.Parts.OfType<OpenCodeTextMessagePart>().Single().Text, StringComparison.Ordinal);

        await session.SubmitAsync("after reattach");
        Assert.Contains(session.Messages, message => message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "after reattach"));
    }

    [Fact]
    public async Task ReattachedIdleUnfinishedFollowUpClassifiesLatestFollowUpPrompt()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-active-root", "start work"),
            server.CreateAssistantMessage("msg-active-tool", "Using tools", "msg-active-root", "tool-calls"),
            server.CreateUserMessage("msg-follow-up", "steer unfinished work"),
        ]);
        server.SetStatus(server.SessionId, new { type = "idle" });

        await using var session = await server.CreateSessionAsync(existingSessionId: server.SessionId);

        await WaitUntilAsync(
            () => session.State == OpenCodeSessionState.Ready
                && session.Messages.Any(message => IsRuntimeTerminalPromptMessage(message, "opencodeavalonia_runtime_prompt_interrupted", "msg-follow-up")),
            TimeSpan.FromSeconds(3));

        Assert.DoesNotContain(session.Messages, message => IsRuntimeTerminalPromptMessage(message, "opencodeavalonia_runtime_prompt_interrupted", "msg-active-root"));
        var interrupted = Assert.Single(session.Messages.Where(message => IsRuntimeTerminalPromptMessage(message, "opencodeavalonia_runtime_prompt_interrupted", "msg-follow-up")));
        Assert.Equal("interrupted", interrupted.Metadata.FinishReason);
        Assert.Contains("Previous run did not finish", interrupted.Parts.OfType<OpenCodeTextMessagePart>().Single().Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExactSessionRestoreMergesPersistedRuntimeTerminalErrorBeforeGenericInterruptedRow()
    {
        var storageRoot = CreateTemporaryDirectory();
        const string promptText = "use unsupported model before restart";

        try
        {
            using var server = new FakeOpenCodeServer();
            var promptMessageId = await PersistRuntimePromptErrorRowAsync(server, storageRoot, promptText);
            server.SetMessages(server.SessionId, [server.CreateUserMessage(promptMessageId, promptText)]);
            server.SetStatus(server.SessionId, new { type = "idle" });

            await using var attached = await server.CreateSessionAsync(
                storageRoot: storageRoot,
                persistenceOptions: CreateTerminalRowPersistenceOptions(),
                existingSessionId: server.SessionId,
                restoreLatestAutosaveOnStart: false);

            await WaitUntilAsync(
                () => attached.State == OpenCodeSessionState.Ready
                    && attached.Messages.Any(message => message.Role == OpenCodeMessageRole.Assistant
                        && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text.Contains("Bad Request", StringComparison.Ordinal))),
                TimeSpan.FromSeconds(3));

            var terminal = Assert.Single(attached.Messages.Where(message => message.Role == OpenCodeMessageRole.Assistant
                && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Metadata.TryGetValue("source", out var source)
                    && string.Equals(source, "opencodeavalonia_runtime_prompt_error", StringComparison.Ordinal))));
            Assert.Equal("error", terminal.Metadata.FinishReason);
            Assert.DoesNotContain(attached.Messages, message => message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Metadata.TryGetValue("source", out var source)
                && string.Equals(source, "opencodeavalonia_runtime_prompt_interrupted", StringComparison.Ordinal)));
            Assert.DoesNotContain("SECRET_token", terminal.Parts.OfType<OpenCodeTextMessagePart>().Single().Text, StringComparison.Ordinal);

            await InvokeRefreshAllAsync(attached, OpenCodeSessionChangeKind.Transcript, CancellationToken.None);
            Assert.Single(attached.Messages.Where(message => message.Role == OpenCodeMessageRole.Assistant
                && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Metadata.TryGetValue("source", out var source)
                    && string.Equals(source, "opencodeavalonia_runtime_prompt_error", StringComparison.Ordinal))));
        }
        finally
        {
            Directory.Delete(storageRoot, recursive: true);
        }
    }

    [Fact]
    public async Task ExactSessionRestoreKeepsGenericInterruptedRowWhenOnlyOlderPromptHasPersistedTerminalError()
    {
        var storageRoot = CreateTemporaryDirectory();
        const string olderPromptText = "older unsupported model before restart";
        const string latestPromptText = "latest unfinished prompt before restart";

        try
        {
            using var server = new FakeOpenCodeServer();
            var olderPromptMessageId = await PersistRuntimePromptErrorRowAsync(server, storageRoot, olderPromptText);
            server.SetMessages(server.SessionId,
            [
                server.CreateUserMessage(olderPromptMessageId, olderPromptText),
                server.CreateUserMessage("msg-latest-unfinished", latestPromptText),
            ]);
            server.SetStatus(server.SessionId, new { type = "idle" });

            await using var attached = await server.CreateSessionAsync(
                storageRoot: storageRoot,
                persistenceOptions: CreateTerminalRowPersistenceOptions(),
                existingSessionId: server.SessionId,
                restoreLatestAutosaveOnStart: false);

            await WaitUntilAsync(
                () => attached.State == OpenCodeSessionState.Ready
                    && attached.Messages.Any(message => message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text.Contains("Bad Request", StringComparison.Ordinal)))
                    && attached.Messages.Any(message => message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text.Contains("Previous run did not finish", StringComparison.Ordinal))),
                TimeSpan.FromSeconds(3));

            var terminalError = Assert.Single(attached.Messages.Where(message => message.Role == OpenCodeMessageRole.Assistant
                && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Metadata.TryGetValue("source", out var source)
                    && string.Equals(source, "opencodeavalonia_runtime_prompt_error", StringComparison.Ordinal))));
            Assert.Equal("error", terminalError.Metadata.FinishReason);
            Assert.Contains(terminalError.Parts.OfType<OpenCodeTextMessagePart>(), part => part.Metadata.TryGetValue("prompt_message_id", out var promptMessageId)
                && string.Equals(promptMessageId, olderPromptMessageId, StringComparison.Ordinal));

            var interrupted = Assert.Single(attached.Messages.Where(message => message.Role == OpenCodeMessageRole.Assistant
                && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Metadata.TryGetValue("source", out var source)
                    && string.Equals(source, "opencodeavalonia_runtime_prompt_interrupted", StringComparison.Ordinal))));
            Assert.Equal("interrupted", interrupted.Metadata.FinishReason);
            Assert.Contains(interrupted.Parts.OfType<OpenCodeTextMessagePart>(), part => part.Text.Contains("Previous run did not finish", StringComparison.Ordinal)
                && part.Metadata.TryGetValue("prompt_message_id", out var promptMessageId)
                && string.Equals(promptMessageId, "msg-latest-unfinished", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(storageRoot, recursive: true);
        }
    }

    [Fact]
    public async Task ExactSessionRestoreSkipsPersistedRuntimeTerminalErrorWhenPromptIsMissing()
    {
        var storageRoot = CreateTemporaryDirectory();

        try
        {
            using var server = new FakeOpenCodeServer();
            await PersistRuntimePromptErrorRowAsync(server, storageRoot, "missing prompt before restart");
            server.SetMessages(server.SessionId, [server.CreateUserMessage("msg-other-prompt", "different unfinished prompt")]);
            server.SetStatus(server.SessionId, new { type = "idle" });

            await using var attached = await server.CreateSessionAsync(
                storageRoot: storageRoot,
                persistenceOptions: CreateTerminalRowPersistenceOptions(),
                existingSessionId: server.SessionId,
                restoreLatestAutosaveOnStart: false);

            await WaitUntilAsync(
                () => attached.Messages.Any(message => message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Metadata.TryGetValue("source", out var source)
                    && string.Equals(source, "opencodeavalonia_runtime_prompt_interrupted", StringComparison.Ordinal))),
                TimeSpan.FromSeconds(3));

            Assert.DoesNotContain(attached.Messages, message => message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text.Contains("Bad Request", StringComparison.Ordinal)));
            Assert.DoesNotContain(attached.Messages, message => message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Metadata.TryGetValue("source", out var source)
                && string.Equals(source, "opencodeavalonia_runtime_prompt_error", StringComparison.Ordinal)));
            Assert.Contains(attached.Messages, message => message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text.Contains("Previous run did not finish", StringComparison.Ordinal)));
        }
        finally
        {
            Directory.Delete(storageRoot, recursive: true);
        }
    }

    [Fact]
    public async Task ExactSessionRestoreSkipsPersistedRuntimeTerminalErrorWhenUpstreamAlreadyCompletedPrompt()
    {
        var storageRoot = CreateTemporaryDirectory();
        const string promptText = "upstream already completed prompt";

        try
        {
            using var server = new FakeOpenCodeServer();
            var promptMessageId = await PersistRuntimePromptErrorRowAsync(server, storageRoot, promptText);
            server.SetMessages(server.SessionId,
            [
                server.CreateUserMessage(promptMessageId, promptText),
                server.CreateAssistantMessage("msg-upstream-terminal", "upstream terminal output", promptMessageId, "error"),
            ]);
            server.SetStatus(server.SessionId, new { type = "idle" });

            await using var attached = await server.CreateSessionAsync(
                storageRoot: storageRoot,
                persistenceOptions: CreateTerminalRowPersistenceOptions(),
                existingSessionId: server.SessionId,
                restoreLatestAutosaveOnStart: false);

            await WaitUntilAsync(
                () => attached.State == OpenCodeSessionState.Ready
                    && attached.Messages.Any(message => message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "upstream terminal output")),
                TimeSpan.FromSeconds(3));

            Assert.DoesNotContain(attached.Messages, message => message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Metadata.TryGetValue("source", out var source)
                && string.Equals(source, "opencodeavalonia_runtime_prompt_error", StringComparison.Ordinal)));
            Assert.DoesNotContain(attached.Messages, message => message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Metadata.TryGetValue("source", out var source)
                && string.Equals(source, "opencodeavalonia_runtime_prompt_interrupted", StringComparison.Ordinal)));
        }
        finally
        {
            Directory.Delete(storageRoot, recursive: true);
        }
    }

    [Fact]
    public async Task ExactSessionRestoreScopesPersistedRuntimeTerminalRowsByExternalEndpointAndServerPath()
    {
        var storageRoot = CreateTemporaryDirectory();
        const string displayPath = @"\\wsl.localhost\Ubuntu\home\operator\repo";
        const string promptText = "external WSL terminal row identity";

        try
        {
            using var server = new FakeOpenCodeServer();
            var promptMessageId = await PersistRuntimePromptErrorRowAsync(
                server,
                storageRoot,
                promptText,
                workspacePath: displayPath,
                serverEndpoint: new Uri("http://localhost:4096"),
                serverWorkspacePath: "/home/operator/repo-a");
            server.SetMessages(server.SessionId, [server.CreateUserMessage(promptMessageId, promptText)]);
            server.SetStatus(server.SessionId, new { type = "idle" });

            await using var mismatchedServerPath = await server.CreateSessionAsync(
                workspacePath: displayPath,
                storageRoot: storageRoot,
                persistenceOptions: CreateTerminalRowPersistenceOptions(),
                existingSessionId: server.SessionId,
                restoreLatestAutosaveOnStart: false,
                serverEndpoint: new Uri("http://localhost:4096"),
                serverWorkspacePath: "/home/operator/repo-b");

            await WaitUntilAsync(
                () => mismatchedServerPath.State == OpenCodeSessionState.Ready
                    && mismatchedServerPath.Messages.Any(message => IsRuntimeTerminalPromptMessage(message, "opencodeavalonia_runtime_prompt_interrupted", promptMessageId)),
                TimeSpan.FromSeconds(3));
            Assert.DoesNotContain(mismatchedServerPath.Messages, message => IsRuntimeTerminalPromptMessage(message, "opencodeavalonia_runtime_prompt_error", promptMessageId));

            await using var mismatchedEndpoint = await server.CreateSessionAsync(
                workspacePath: displayPath,
                storageRoot: storageRoot,
                persistenceOptions: CreateTerminalRowPersistenceOptions(),
                existingSessionId: server.SessionId,
                restoreLatestAutosaveOnStart: false,
                serverEndpoint: new Uri("http://localhost:4097"),
                serverWorkspacePath: "/home/operator/repo-a");

            await WaitUntilAsync(
                () => mismatchedEndpoint.State == OpenCodeSessionState.Ready
                    && mismatchedEndpoint.Messages.Any(message => IsRuntimeTerminalPromptMessage(message, "opencodeavalonia_runtime_prompt_interrupted", promptMessageId)),
                TimeSpan.FromSeconds(3));
            Assert.DoesNotContain(mismatchedEndpoint.Messages, message => IsRuntimeTerminalPromptMessage(message, "opencodeavalonia_runtime_prompt_error", promptMessageId));

            await using var matchedServerPath = await server.CreateSessionAsync(
                workspacePath: displayPath,
                storageRoot: storageRoot,
                persistenceOptions: CreateTerminalRowPersistenceOptions(),
                existingSessionId: server.SessionId,
                restoreLatestAutosaveOnStart: false,
                serverEndpoint: new Uri("http://localhost:4096"),
                serverWorkspacePath: "/home/operator/repo-a");

            await WaitUntilAsync(
                () => matchedServerPath.State == OpenCodeSessionState.Ready
                    && matchedServerPath.Messages.Any(message => IsRuntimeTerminalPromptMessage(message, "opencodeavalonia_runtime_prompt_error", promptMessageId)),
                TimeSpan.FromSeconds(3));
            Assert.DoesNotContain(matchedServerPath.Messages, message => IsRuntimeTerminalPromptMessage(message, "opencodeavalonia_runtime_prompt_interrupted", promptMessageId));
        }
        finally
        {
            Directory.Delete(storageRoot, recursive: true);
        }
    }

    [Fact]
    public async Task CleanReattachDoesNotClassifyLaterIdleUnfinishedTurnAsInterrupted()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-clean-user", "completed before reattach"),
            server.CreateAssistantMessage("msg-clean-assistant", "complete", "msg-clean-user", "stop"),
        ]);
        server.SetStatus(server.SessionId, new { type = "idle" });

        await using var session = await server.CreateSessionAsync(existingSessionId: server.SessionId);

        await WaitUntilAsync(
            () => session.State == OpenCodeSessionState.Ready
                && session.Messages.Any(message => message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "complete")),
            TimeSpan.FromSeconds(3));
        Assert.DoesNotContain(session.Messages, IsRuntimeTerminalPromptMessage);

        server.SetMessages(session.SessionId,
        [
            server.CreateUserMessage("msg-clean-user", "completed before reattach"),
            server.CreateAssistantMessage("msg-clean-assistant", "complete", "msg-clean-user", "stop"),
            server.CreateUserMessage("msg-ordinary-idle-user", "ordinary same-process turn"),
        ]);
        server.SetStatus(session.SessionId, new { type = "idle" });
        server.PushEvent("session.updated", new { sessionID = session.SessionId });
        server.PushEvent("session.idle", new { sessionID = session.SessionId });

        await WaitUntilAsync(
            () => session.Messages.Any(message => message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "ordinary same-process turn"))
                && (session.State == OpenCodeSessionState.Running || session.Messages.Any(IsRuntimeTerminalPromptMessage)),
            TimeSpan.FromSeconds(3));

        Assert.DoesNotContain(session.Messages, IsRuntimeTerminalPromptMessage);
        Assert.Equal(OpenCodeSessionState.Running, session.State);
        Assert.Equal("Starting response", session.StatusText);

        static bool IsRuntimeTerminalPromptMessage(OpenCodeMessage message)
        {
            return message.Role == OpenCodeMessageRole.Assistant
                && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Metadata.TryGetValue("source", out var source)
                    && (string.Equals(source, "opencodeavalonia_runtime_prompt_interrupted", StringComparison.Ordinal)
                        || string.Equals(source, "opencodeavalonia_runtime_prompt_error", StringComparison.Ordinal)));
        }
    }

    [Fact]
    public async Task SubmittedPromptSameIdIgnoresCallerCancellationAfterPostCommit()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var gate = server.DelayNextPromptAsyncRequest();
        using var cancellation = new CancellationTokenSource();
        const string promptText = "accepted before caller cancellation";

        var submitTask = session.SubmitAsync(promptText, cancellation.Token);
        try
        {
            await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.NotNull(server.LastPromptBodyJson);
            using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
            var promptMessageId = prompt.RootElement.GetProperty("messageID").GetString();
            Assert.False(string.IsNullOrWhiteSpace(promptMessageId));

            PushUserMessageUpdatedWithoutParts(server, session.SessionId, promptMessageId!);
            server.PushEvent("message.part.updated", new
            {
                sessionID = session.SessionId,
                part = new
                {
                    id = "part-cancelled-accepted-prompt",
                    messageID = promptMessageId,
                    type = "text",
                    text = promptText,
                },
            });

            await WaitUntilAsync(
                () => session.ExportDiagnosticSnapshot().Events.Any(entry =>
                    entry.Kind == "submitted-prompt-slot"
                    && entry.Action == "accepted:same-id-part"
                    && entry.MessageId == promptMessageId
                    && entry.PartId == "part-cancelled-accepted-prompt"),
                TimeSpan.FromSeconds(3));

            cancellation.Cancel();
            gate.Release();
            await submitTask;

            await WaitUntilAsync(
                () => !string.Equals(session.StatusText, "Submitting prompt...", StringComparison.Ordinal),
                TimeSpan.FromSeconds(3));
            Assert.Equal(OpenCodeSessionState.Running, session.State);
            Assert.Equal("Starting response", session.StatusText);
            Assert.Contains(session.Messages, message =>
                string.Equals(message.Id, promptMessageId, StringComparison.Ordinal)
                && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == promptText));
        }
        finally
        {
            gate.Release();
        }
    }

    [Fact]
    public async Task SubmittedPromptDifferentIdIgnoresCallerCancellationAfterPostCommit()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var gate = server.DelayNextPromptAsyncRequest();
        using var cancellation = new CancellationTokenSource();
        const string promptText = "different id accepted before caller cancellation";
        const string authoritativeMessageId = "msg_authoritative_cancelled_prompt";

        var submitTask = session.SubmitAsync(promptText, cancellation.Token);
        try
        {
            await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.NotNull(server.LastPromptBodyJson);
            using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
            var optimisticMessageId = prompt.RootElement.GetProperty("messageID").GetString();
            Assert.False(string.IsNullOrWhiteSpace(optimisticMessageId));

            PushUserMessageEvents(server, session.SessionId, authoritativeMessageId, promptText);
            await WaitUntilAsync(
                () => session.Messages.Any(message => string.Equals(message.Id, authoritativeMessageId, StringComparison.Ordinal))
                    && CountUserMessagesWithText(session, promptText) == 1,
                TimeSpan.FromSeconds(3));

            cancellation.Cancel();
            gate.Release();
            await submitTask;

            await WaitUntilAsync(
                () => !string.Equals(session.StatusText, "Submitting prompt...", StringComparison.Ordinal),
                TimeSpan.FromSeconds(3));
            Assert.Equal(OpenCodeSessionState.Running, session.State);
            Assert.Equal("Starting response", session.StatusText);
            Assert.Equal(1, CountUserMessagesWithText(session, promptText));
            Assert.Contains(session.Messages, message => string.Equals(message.Id, authoritativeMessageId, StringComparison.Ordinal));
            Assert.DoesNotContain(session.Messages, message => string.Equals(message.Id, optimisticMessageId, StringComparison.Ordinal));
        }
        finally
        {
            gate.Release();
        }
    }

    [Fact]
    public async Task SubmittedPromptAssistantActivityDoesNotDemoteWaitingForApproval()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var gate = server.DelayNextPromptAsyncRequest();

        var submitTask = session.SubmitAsync("approval should stay pending");
        try
        {
            await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.NotNull(server.LastPromptBodyJson);
            using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
            var promptMessageId = prompt.RootElement.GetProperty("messageID").GetString();
            Assert.False(string.IsNullOrWhiteSpace(promptMessageId));

            server.SetPermissions(session.SessionId, [server.CreateApproval("perm-submit-activity", "edit", "call-1", promptMessageId!)]);
            server.PushEvent("permission.asked", new
            {
                sessionID = session.SessionId,
            });

            await WaitUntilAsync(
                () => session.State == OpenCodeSessionState.WaitingForApproval && session.PendingApproval is not null,
                TimeSpan.FromSeconds(3));

            server.PushEvent("message.updated", new
            {
                sessionID = session.SessionId,
                info = new
                {
                    id = "msg-assistant-while-approval-pending",
                    role = "assistant",
                    parentID = promptMessageId,
                    time = new
                    {
                        created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                    },
                },
            });

            await WaitUntilAsync(
                () => session.Messages.Any(message => message.Id == "msg-assistant-while-approval-pending"),
                TimeSpan.FromSeconds(3));

            Assert.Equal(OpenCodeSessionState.WaitingForApproval, session.State);
            Assert.NotNull(session.PendingApproval);
        }
        finally
        {
            gate.Release();
        }

        await submitTask;
    }

    [Fact]
    public async Task SubmittedPromptSameIdRealPartAdoptsOptimisticSlotWithoutDuplicateTextParts()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var gate = server.DelayNextPromptAsyncRequest();
        const string promptText = "test";
        string? promptMessageId = null;
        var maxMatchingTextParts = 0;
        string? duplicatePlainTextSource = null;

        session.Changed += (_, args) =>
        {
            if (!args.HasChange(OpenCodeSessionChangeKind.Transcript) || string.IsNullOrWhiteSpace(promptMessageId))
            {
                return;
            }

            var snapshot = GetSubmittedPromptTextPartSnapshot(session, promptMessageId, promptText);
            maxMatchingTextParts = Math.Max(maxMatchingTextParts, snapshot.MatchingTextPartCount);
            if (string.Equals(snapshot.PlainTextSource, promptText + Environment.NewLine + promptText, StringComparison.Ordinal))
            {
                duplicatePlainTextSource = snapshot.PlainTextSource;
            }
        };

        var submitTask = session.SubmitAsync(promptText);
        try
        {
            await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.NotNull(server.LastPromptBodyJson);
            using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
            promptMessageId = prompt.RootElement.GetProperty("messageID").GetString();
            Assert.False(string.IsNullOrWhiteSpace(promptMessageId));
            maxMatchingTextParts = Math.Max(
                maxMatchingTextParts,
                GetSubmittedPromptTextPartSnapshot(session, promptMessageId!, promptText).MatchingTextPartCount);

            PushUserMessageUpdatedWithoutParts(server, session.SessionId, promptMessageId!);
            server.PushEvent("message.part.updated", new
            {
                sessionID = session.SessionId,
                part = new
                {
                    id = "part-real-submitted-prompt",
                    messageID = promptMessageId,
                    type = "text",
                    text = promptText,
                },
            });

            await WaitUntilAsync(
                () => GetSubmittedPromptTextPartSnapshot(session, promptMessageId!, promptText).MatchingTextPartCount != 1
                    || session.ExportDiagnosticSnapshot().Events.Any(entry =>
                        entry.Kind == "submitted-prompt-slot"
                        && entry.Action == "accepted:same-id-part"
                        && entry.MessageId == promptMessageId
                        && entry.PartId == "part-real-submitted-prompt"),
                TimeSpan.FromSeconds(3));

            var finalSnapshot = GetSubmittedPromptTextPartSnapshot(session, promptMessageId!, promptText);
            maxMatchingTextParts = Math.Max(maxMatchingTextParts, finalSnapshot.MatchingTextPartCount);
            Assert.Equal(1, finalSnapshot.MatchingTextPartCount);
            Assert.Equal(1, maxMatchingTextParts);
            Assert.NotEqual(promptText + Environment.NewLine + promptText, finalSnapshot.PlainTextSource);
            Assert.Null(duplicatePlainTextSource);
        }
        finally
        {
            gate.Release();
        }

        await submitTask;
    }

    [Fact]
    public async Task SubmittedPromptSameIdNoPartCatchUpStillRollsBackWhenPromptPostFails()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        server.FailNextPrompt();
        var gate = server.DelayNextPromptAsyncRequest();
        const string promptText = "same id no part rollback prompt";

        var submitTask = session.SubmitAsync(promptText);
        try
        {
            await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.NotNull(server.LastPromptBodyJson);
            using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
            var promptMessageId = prompt.RootElement.GetProperty("messageID").GetString();
            Assert.False(string.IsNullOrWhiteSpace(promptMessageId));

            PushUserMessageUpdatedWithoutParts(server, session.SessionId, promptMessageId!);
            await WaitUntilAsync(
                () => session.ExportDiagnosticSnapshot().Events.Any(entry =>
                    entry.EventType == "message.updated" && entry.MessageId == promptMessageId),
                TimeSpan.FromSeconds(3));

            gate.Release();
            await Assert.ThrowsAnyAsync<Exception>(async () => await submitTask);

            await WaitUntilAsync(
                () => session.Messages.All(message => !string.Equals(message.Id, promptMessageId, StringComparison.Ordinal)),
                TimeSpan.FromSeconds(3));
        }
        finally
        {
            gate.Release();
        }
    }

    [Fact]
    public async Task SubmittedPromptSameIdNoPartRefreshStillRollsBackWhenPromptPostFails()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        server.FailNextPrompt();
        var gate = server.DelayNextPromptAsyncRequest();
        const string promptText = "same id no part refresh rollback prompt";

        var submitTask = session.SubmitAsync(promptText);
        try
        {
            await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.NotNull(server.LastPromptBodyJson);
            using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
            var promptMessageId = prompt.RootElement.GetProperty("messageID").GetString();
            Assert.False(string.IsNullOrWhiteSpace(promptMessageId));

            var completedRefreshesBefore = session.ExportDiagnosticSnapshot().Refreshes.Count(entry => entry.Phase == "complete");
            server.SetMessages(session.SessionId, [CreateUserMessageWithoutParts(promptMessageId!)]);
            server.PushEvent("session.updated", new
            {
                sessionID = session.SessionId,
            });

            await WaitUntilAsync(
                () => session.ExportDiagnosticSnapshot().Refreshes.Count(entry => entry.Phase == "complete") > completedRefreshesBefore,
                TimeSpan.FromSeconds(3));
            Assert.Contains(session.Messages, message =>
                string.Equals(message.Id, promptMessageId, StringComparison.Ordinal)
                && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => string.Equals(part.Text, promptText, StringComparison.Ordinal)));

            gate.Release();
            await Assert.ThrowsAnyAsync<Exception>(async () => await submitTask);

            await WaitUntilAsync(
                () => session.Messages.All(message => !string.Equals(message.Id, promptMessageId, StringComparison.Ordinal)),
                TimeSpan.FromSeconds(3));
        }
        finally
        {
            gate.Release();
        }
    }

    [Fact]
    public async Task SubmittedPromptSameIdEquivalentRealPartSurvivesFailedPromptPostOnce()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        server.FailNextPrompt();
        var gate = server.DelayNextPromptAsyncRequest();
        const string promptText = "same id accepted equivalent prompt";

        var submitTask = session.SubmitAsync(promptText);
        try
        {
            await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.NotNull(server.LastPromptBodyJson);
            using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
            var promptMessageId = prompt.RootElement.GetProperty("messageID").GetString();
            Assert.False(string.IsNullOrWhiteSpace(promptMessageId));

            PushUserMessageUpdatedWithoutParts(server, session.SessionId, promptMessageId!);
            server.PushEvent("message.part.updated", new
            {
                sessionID = session.SessionId,
                part = new
                {
                    id = "part-real-accepted-prompt",
                    messageID = promptMessageId,
                    type = "text",
                    text = promptText,
                },
            });

            await WaitUntilAsync(
                () => GetSubmittedPromptTextPartSnapshot(session, promptMessageId!, promptText).MatchingTextPartCount != 1
                    || session.ExportDiagnosticSnapshot().Events.Any(entry =>
                        entry.Kind == "submitted-prompt-slot"
                        && entry.Action == "accepted:same-id-part"
                        && entry.MessageId == promptMessageId
                        && entry.PartId == "part-real-accepted-prompt"),
                TimeSpan.FromSeconds(3));

            gate.Release();
            await Assert.ThrowsAnyAsync<Exception>(async () => await submitTask);

            var message = Assert.Single(session.Messages.Where(message => string.Equals(message.Id, promptMessageId, StringComparison.Ordinal)));
            Assert.Equal(1, message.Parts.OfType<OpenCodeTextMessagePart>().Count(part => string.Equals(part.Text, promptText, StringComparison.Ordinal)));
            Assert.NotEqual(promptText + Environment.NewLine + promptText, GetSubmittedPromptTextPartSnapshot(session, promptMessageId!, promptText).PlainTextSource);
        }
        finally
        {
            gate.Release();
        }
    }

    [Fact]
    public async Task SubmittedPromptSameIdEquivalentRefreshPartSurvivesFailedPromptPostOnce()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        server.FailNextPrompt();
        var gate = server.DelayNextPromptAsyncRequest();
        const string promptText = "same id accepted equivalent refresh prompt";

        var submitTask = session.SubmitAsync(promptText);
        try
        {
            await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.NotNull(server.LastPromptBodyJson);
            using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
            var promptMessageId = prompt.RootElement.GetProperty("messageID").GetString();
            Assert.False(string.IsNullOrWhiteSpace(promptMessageId));

            var completedRefreshesBefore = session.ExportDiagnosticSnapshot().Refreshes.Count(entry => entry.Phase == "complete");
            server.SetMessages(session.SessionId, [CreateUserMessageWithTextPartId(promptMessageId!, promptText, "part-real-refresh-accepted-prompt")]);
            await InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.Transcript, CancellationToken.None);

            await WaitUntilAsync(
                () => session.ExportDiagnosticSnapshot().Events.Any(entry =>
                        entry.Kind == "submitted-prompt-slot"
                        && entry.Action == "accepted:same-id-refresh-part"
                        && entry.MessageId == promptMessageId
                        && entry.PartId == "part-real-refresh-accepted-prompt")
                    && session.ExportDiagnosticSnapshot().Refreshes.Count(entry => entry.Phase == "complete") > completedRefreshesBefore,
                TimeSpan.FromSeconds(3));

            gate.Release();
            await Assert.ThrowsAnyAsync<Exception>(async () => await submitTask);

            var message = Assert.Single(session.Messages.Where(message => string.Equals(message.Id, promptMessageId, StringComparison.Ordinal)));
            Assert.Equal(1, message.Parts.OfType<OpenCodeTextMessagePart>().Count(part => string.Equals(part.Text, promptText, StringComparison.Ordinal)));
            Assert.NotEqual(promptText + Environment.NewLine + promptText, GetSubmittedPromptTextPartSnapshot(session, promptMessageId!, promptText).PlainTextSource);
        }
        finally
        {
            gate.Release();
        }
    }

    [Fact]
    public async Task SubmittedPromptDoesNotDuplicateWhenRefreshContainsEquivalentPromptWhileRequestIsPending()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var gate = server.DelayNextPromptAsyncRequest();
        const string promptText = "refresh pending prompt";
        const string authoritativeMessageId = "msg_authoritative_refresh_prompt";
        var maxPromptCount = 0;

        session.Changed += (_, args) =>
        {
            if (args.HasChange(OpenCodeSessionChangeKind.Transcript))
            {
                maxPromptCount = Math.Max(maxPromptCount, CountUserMessagesWithText(session, promptText));
            }
        };

        var submitTask = session.SubmitAsync(promptText);
        try
        {
            await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));
            maxPromptCount = Math.Max(maxPromptCount, CountUserMessagesWithText(session, promptText));
            server.SetMessages(session.SessionId, [CreateUserMessageWithTextPartId(authoritativeMessageId, promptText, "part-10")]);
            await InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.Transcript, CancellationToken.None);

            await WaitUntilAsync(
                () => session.Messages.Any(message => string.Equals(message.Id, authoritativeMessageId, StringComparison.Ordinal)),
                TimeSpan.FromSeconds(3));

            maxPromptCount = Math.Max(maxPromptCount, CountUserMessagesWithText(session, promptText));
            Assert.Equal(1, maxPromptCount);
            Assert.Equal(1, CountUserMessagesWithText(session, promptText));
            Assert.Contains(session.Messages, message => string.Equals(message.Id, authoritativeMessageId, StringComparison.Ordinal));
        }
        finally
        {
            gate.Release();
        }

        await submitTask;
    }

    [Fact]
    public async Task SubmittedPromptDoesNotDuplicateWhenRefreshContainsPromptBeforePartsArrive()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var gate = server.DelayNextPromptAsyncRequest();
        const string promptText = "refresh prompt before parts arrive";
        const string authoritativeMessageId = "msg_authoritative_refresh_no_parts_prompt";
        string? optimisticMessageId = null;
        var maxPromptRows = 0;

        session.Changed += (_, args) =>
        {
            if (!args.HasChange(OpenCodeSessionChangeKind.Transcript) || string.IsNullOrWhiteSpace(optimisticMessageId))
            {
                return;
            }

            maxPromptRows = Math.Max(maxPromptRows, CountSubmittedPromptRows(session, promptText, optimisticMessageId, authoritativeMessageId));
        };

        var submitTask = session.SubmitAsync(promptText);
        try
        {
            await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.NotNull(server.LastPromptBodyJson);
            using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
            optimisticMessageId = prompt.RootElement.GetProperty("messageID").GetString();
            Assert.False(string.IsNullOrWhiteSpace(optimisticMessageId));
            maxPromptRows = Math.Max(maxPromptRows, CountSubmittedPromptRows(session, promptText, optimisticMessageId!, authoritativeMessageId));

            server.SetMessages(session.SessionId, [CreateUserMessageWithoutParts(authoritativeMessageId)]);
            await InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.Transcript, CancellationToken.None);

            await WaitUntilAsync(
                () => CountSubmittedPromptRows(session, promptText, optimisticMessageId!, authoritativeMessageId) == 1
                    && session.Messages.Any(message => string.Equals(message.Id, optimisticMessageId, StringComparison.Ordinal))
                    && session.Messages.All(message => !string.Equals(message.Id, authoritativeMessageId, StringComparison.Ordinal)),
                TimeSpan.FromSeconds(3));

            Assert.Equal(1, CountSubmittedPromptRows(session, promptText, optimisticMessageId!, authoritativeMessageId));
            Assert.Contains(session.Messages, message => string.Equals(message.Id, optimisticMessageId, StringComparison.Ordinal));
            Assert.DoesNotContain(session.Messages, message => string.Equals(message.Id, authoritativeMessageId, StringComparison.Ordinal));

            server.SetMessages(session.SessionId, [CreateUserMessageWithTextPartId(authoritativeMessageId, promptText, "part-10")]);
            await InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.Transcript, CancellationToken.None);

            await WaitUntilAsync(
                () => session.Messages.Any(message => string.Equals(message.Id, authoritativeMessageId, StringComparison.Ordinal))
                    && CountSubmittedPromptRows(session, promptText, optimisticMessageId!, authoritativeMessageId) == 1,
                TimeSpan.FromSeconds(3));

            maxPromptRows = Math.Max(maxPromptRows, CountSubmittedPromptRows(session, promptText, optimisticMessageId!, authoritativeMessageId));
            Assert.Equal(1, maxPromptRows);
            Assert.DoesNotContain(session.Messages, message => string.Equals(message.Id, optimisticMessageId, StringComparison.Ordinal));
            Assert.Contains(session.Messages, message => string.Equals(message.Id, authoritativeMessageId, StringComparison.Ordinal));
        }
        finally
        {
            gate.Release();
        }

        await submitTask;
    }

    [Fact]
    public async Task SubmittedPromptDoesNotDuplicateWhenSseContainsEquivalentPromptWhileRequestIsPending()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var gate = server.DelayNextPromptAsyncRequest();
        const string promptText = "sse pending prompt";
        const string authoritativeMessageId = "msg_authoritative_sse_prompt";
        var maxPromptCount = 0;

        session.Changed += (_, args) =>
        {
            if (args.HasChange(OpenCodeSessionChangeKind.Transcript))
            {
                maxPromptCount = Math.Max(maxPromptCount, CountUserMessagesWithText(session, promptText));
            }
        };

        var submitTask = session.SubmitAsync(promptText);
        try
        {
            await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));
            maxPromptCount = Math.Max(maxPromptCount, CountUserMessagesWithText(session, promptText));
            PushUserMessageEvents(server, session.SessionId, authoritativeMessageId, promptText);

            await WaitUntilAsync(
                () => session.Messages.Any(message => string.Equals(message.Id, authoritativeMessageId, StringComparison.Ordinal)
                    && CountUserMessagesWithText(session, promptText) == 1),
                TimeSpan.FromSeconds(3));

            maxPromptCount = Math.Max(maxPromptCount, CountUserMessagesWithText(session, promptText));
            Assert.Equal(1, maxPromptCount);
            Assert.Equal(1, CountUserMessagesWithText(session, promptText));
            Assert.Contains(session.Messages, message => string.Equals(message.Id, authoritativeMessageId, StringComparison.Ordinal));
        }
        finally
        {
            gate.Release();
        }

        await submitTask;
    }

    [Fact]
    public async Task SubmittedPromptPartialMessageUpdatedDoesNotExposeDuplicatePrompt()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var gate = server.DelayNextPromptAsyncRequest();
        const string promptText = "partial message updated prompt";
        const string authoritativeMessageId = "msg_authoritative_partial_prompt";
        string? optimisticMessageId = null;
        var maxPromptRows = 0;

        session.Changed += (_, args) =>
        {
            if (!args.HasChange(OpenCodeSessionChangeKind.Transcript) || string.IsNullOrWhiteSpace(optimisticMessageId))
            {
                return;
            }

            maxPromptRows = Math.Max(maxPromptRows, CountSubmittedPromptRows(session, promptText, optimisticMessageId, authoritativeMessageId));
        };

        var submitTask = session.SubmitAsync(promptText);
        try
        {
            await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.NotNull(server.LastPromptBodyJson);
            using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
            optimisticMessageId = prompt.RootElement.GetProperty("messageID").GetString();
            Assert.False(string.IsNullOrWhiteSpace(optimisticMessageId));
            maxPromptRows = Math.Max(maxPromptRows, CountSubmittedPromptRows(session, promptText, optimisticMessageId!, authoritativeMessageId));

            server.PushEvent("message.updated", new
            {
                sessionID = session.SessionId,
                info = new
                {
                    id = authoritativeMessageId,
                    role = "user",
                    time = new
                    {
                        created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                    },
                },
            });

            await WaitUntilAsync(
                () => session.ExportDiagnosticSnapshot().Events.Any(entry => entry.Kind == "pending-prompt-alias" && entry.Action == "accepted:parts-not-ready"),
                TimeSpan.FromSeconds(3));

            Assert.Equal(1, CountSubmittedPromptRows(session, promptText, optimisticMessageId!, authoritativeMessageId));
            Assert.Contains(session.Messages, message => string.Equals(message.Id, optimisticMessageId, StringComparison.Ordinal));
            Assert.DoesNotContain(session.Messages, message => string.Equals(message.Id, authoritativeMessageId, StringComparison.Ordinal));

            server.PushEvent("message.part.updated", new
            {
                sessionID = session.SessionId,
                part = new
                {
                    id = "part-10",
                    messageID = authoritativeMessageId,
                    type = "text",
                    text = promptText,
                },
            });

            await WaitUntilAsync(
                () => session.Messages.Any(message => string.Equals(message.Id, authoritativeMessageId, StringComparison.Ordinal))
                    && CountSubmittedPromptRows(session, promptText, optimisticMessageId!, authoritativeMessageId) == 1,
                TimeSpan.FromSeconds(3));

            maxPromptRows = Math.Max(maxPromptRows, CountSubmittedPromptRows(session, promptText, optimisticMessageId!, authoritativeMessageId));
            Assert.Equal(1, maxPromptRows);
            Assert.DoesNotContain(session.Messages, message => string.Equals(message.Id, optimisticMessageId, StringComparison.Ordinal));
            Assert.Contains(session.Messages, message => string.Equals(message.Id, authoritativeMessageId, StringComparison.Ordinal));
        }
        finally
        {
            gate.Release();
        }

        await submitTask;
    }

    [Fact]
    public async Task SubmittedPromptProvisionalAliasRollsBackWhenPromptPostFailsBeforePartsArrive()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        server.FailNextPrompt();
        var gate = server.DelayNextPromptAsyncRequest();
        const string promptText = "rollback provisional alias prompt";
        const string authoritativeMessageId = "msg_authoritative_rollback_provisional_prompt";

        var submitTask = session.SubmitAsync(promptText);
        try
        {
            await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.NotNull(server.LastPromptBodyJson);
            using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
            var optimisticMessageId = prompt.RootElement.GetProperty("messageID").GetString();
            Assert.False(string.IsNullOrWhiteSpace(optimisticMessageId));

            server.PushEvent("message.updated", new
            {
                sessionID = session.SessionId,
                info = new
                {
                    id = authoritativeMessageId,
                    role = "user",
                    time = new
                    {
                        created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                    },
                },
            });

            await WaitUntilAsync(
                () => session.ExportDiagnosticSnapshot().Events.Any(entry => entry.Kind == "pending-prompt-alias" && entry.Action == "accepted:parts-not-ready"),
                TimeSpan.FromSeconds(3));

            gate.Release();
            await Assert.ThrowsAnyAsync<Exception>(async () => await submitTask);

            await WaitUntilAsync(
                () => !session.Messages.Any(message => string.Equals(message.Id, optimisticMessageId, StringComparison.Ordinal))
                    && !session.Messages.Any(message => string.Equals(message.Id, authoritativeMessageId, StringComparison.Ordinal)),
                TimeSpan.FromSeconds(3));
        }
        finally
        {
            gate.Release();
        }
    }

    [Fact]
    public async Task SubmittedPromptProvisionalAliasClearsWhenStartingNewConversation()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var firstGate = server.DelayNextPromptAsyncRequest();
        const string firstPromptText = "stale reset provisional alias prompt";
        const string firstAuthoritativeMessageId = "msg_authoritative_reset_stale_prompt";
        const string secondPromptText = "after reset provisional alias prompt";
        const string secondAuthoritativeMessageId = "msg_authoritative_after_reset_prompt";
        string? firstOptimisticMessageId = null;

        var firstSubmitTask = session.SubmitAsync(firstPromptText);
        try
        {
            await firstGate.Started.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.NotNull(server.LastPromptBodyJson);
            using (var prompt = JsonDocument.Parse(server.LastPromptBodyJson!))
            {
                firstOptimisticMessageId = prompt.RootElement.GetProperty("messageID").GetString();
            }

            Assert.False(string.IsNullOrWhiteSpace(firstOptimisticMessageId));
            PushUserMessageUpdatedWithoutParts(server, session.SessionId, firstAuthoritativeMessageId);

            await WaitUntilAsync(
                () => HasPendingPromptAliasDiagnostic(session, firstAuthoritativeMessageId, "accepted:parts-not-ready"),
                TimeSpan.FromSeconds(3));

            server.SetMessages(session.SessionId,
            [
                server.CreateUserMessage(firstOptimisticMessageId!, firstPromptText),
                server.CreateAssistantMessage("msg_reset_final_answer", "done", firstOptimisticMessageId!, "stop"),
            ]);

            firstGate.Release();
            await firstSubmitTask;

            server.SetStatus(session.SessionId, new { type = "idle" });
            server.PushEvent("session.updated", new { sessionID = session.SessionId });
            server.PushEvent("session.idle", new { sessionID = session.SessionId });

            await WaitUntilAsync(
                () => session.State == OpenCodeSessionState.Ready,
                TimeSpan.FromSeconds(3));

            await session.StartNewConversationAsync();

            var secondGate = server.DelayNextPromptAsyncRequest();
            var secondSubmitTask = session.SubmitAsync(secondPromptText);
            try
            {
                await secondGate.Started.WaitAsync(TimeSpan.FromSeconds(3));
                PushUserMessageUpdatedWithoutParts(server, session.SessionId, secondAuthoritativeMessageId);

                await WaitUntilAsync(
                    () => HasPendingPromptAliasDiagnostic(session, secondAuthoritativeMessageId, "accepted:parts-not-ready"),
                    TimeSpan.FromSeconds(3));

                Assert.DoesNotContain(session.ExportDiagnosticSnapshot().Events, entry =>
                    entry.Kind == "pending-prompt-alias"
                    && entry.Action == "rejected:provisional-already-active"
                    && entry.MessageId == secondAuthoritativeMessageId);
            }
            finally
            {
                secondGate.Release();
            }

            await secondSubmitTask;
        }
        finally
        {
            firstGate.Release();
        }
    }

    [Fact]
    public async Task SubmittedPromptProvisionalAliasClearsWhenPreviousOptimisticIdCatchesUpBeforeNextPrompt()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var firstGate = server.DelayNextPromptAsyncRequest();
        const string firstPromptText = "catch up provisional alias prompt";
        const string firstAuthoritativeMessageId = "msg_authoritative_caught_up_stale_prompt";
        const string secondPromptText = "after caught up provisional alias prompt";
        const string secondAuthoritativeMessageId = "msg_authoritative_after_caught_up_prompt";
        string? firstOptimisticMessageId = null;

        var firstSubmitTask = session.SubmitAsync(firstPromptText);
        try
        {
            await firstGate.Started.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.NotNull(server.LastPromptBodyJson);
            using (var prompt = JsonDocument.Parse(server.LastPromptBodyJson!))
            {
                firstOptimisticMessageId = prompt.RootElement.GetProperty("messageID").GetString();
            }

            Assert.False(string.IsNullOrWhiteSpace(firstOptimisticMessageId));
            PushUserMessageUpdatedWithoutParts(server, session.SessionId, firstAuthoritativeMessageId);

            await WaitUntilAsync(
                () => HasPendingPromptAliasDiagnostic(session, firstAuthoritativeMessageId, "accepted:parts-not-ready"),
                TimeSpan.FromSeconds(3));

            server.SetMessages(session.SessionId,
            [
                server.CreateUserMessage(firstOptimisticMessageId!, firstPromptText),
                server.CreateAssistantMessage("msg_caught_up_final_answer", "done", firstOptimisticMessageId!, "stop"),
            ]);

            firstGate.Release();
            await firstSubmitTask;

            server.SetStatus(session.SessionId, new { type = "idle" });
            server.PushEvent("session.updated", new { sessionID = session.SessionId });
            server.PushEvent("session.idle", new { sessionID = session.SessionId });

            await WaitUntilAsync(
                () => session.State == OpenCodeSessionState.Ready
                    && session.Messages.Any(message => string.Equals(message.Id, firstOptimisticMessageId, StringComparison.Ordinal)),
                TimeSpan.FromSeconds(3));

            var secondGate = server.DelayNextPromptAsyncRequest();
            var secondSubmitTask = session.SubmitAsync(secondPromptText);
            try
            {
                await secondGate.Started.WaitAsync(TimeSpan.FromSeconds(3));
                PushUserMessageUpdatedWithoutParts(server, session.SessionId, secondAuthoritativeMessageId);

                await WaitUntilAsync(
                    () => HasPendingPromptAliasDiagnostic(session, secondAuthoritativeMessageId, "accepted:parts-not-ready"),
                    TimeSpan.FromSeconds(3));

                Assert.DoesNotContain(session.ExportDiagnosticSnapshot().Events, entry =>
                    entry.Kind == "pending-prompt-alias"
                    && entry.Action == "rejected:provisional-already-active"
                    && entry.MessageId == secondAuthoritativeMessageId);
            }
            finally
            {
                secondGate.Release();
            }

            await secondSubmitTask;
        }
        finally
        {
            firstGate.Release();
        }
    }

    [Fact]
    public async Task SubmittedPromptProvisionalAliasDoesNotPreservePriorDuplicateWhenNextPromptStartsBeforeCatchUp()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var firstGate = server.DelayNextPromptAsyncRequest();
        const string firstPromptText = "no catch up before next prompt";
        const string firstAuthoritativeMessageId = "msg_authoritative_late_prior_prompt";
        const string secondPromptText = "next prompt keeps alias working";
        const string secondAuthoritativeMessageId = "msg_authoritative_next_prompt_after_late_prior";
        string? firstOptimisticMessageId = null;
        string? secondOptimisticMessageId = null;

        var firstSubmitTask = session.SubmitAsync(firstPromptText);
        try
        {
            await firstGate.Started.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.NotNull(server.LastPromptBodyJson);
            using (var prompt = JsonDocument.Parse(server.LastPromptBodyJson!))
            {
                firstOptimisticMessageId = prompt.RootElement.GetProperty("messageID").GetString();
            }

            Assert.False(string.IsNullOrWhiteSpace(firstOptimisticMessageId));
            var firstOptimisticMessage = Assert.Single(session.Messages, message => string.Equals(message.Id, firstOptimisticMessageId, StringComparison.Ordinal));
            PushUserMessageUpdatedWithoutParts(server, session.SessionId, firstAuthoritativeMessageId);

            await WaitUntilAsync(
                () => HasPendingPromptAliasDiagnostic(session, firstAuthoritativeMessageId, "accepted:parts-not-ready"),
                TimeSpan.FromSeconds(3));

            server.SetMessages(session.SessionId,
            [
                server.CreateAssistantMessage(
                    "msg_no_catch_up_final_answer",
                    "done",
                    firstOptimisticMessageId!,
                    "stop",
                    firstOptimisticMessage.CreatedAt.AddMilliseconds(-1)),
            ]);

            firstGate.Release();
            await firstSubmitTask;

            server.SetStatus(session.SessionId, new { type = "idle" });
            server.PushEvent("session.updated", new { sessionID = session.SessionId });
            server.PushEvent("session.idle", new { sessionID = session.SessionId });

            await WaitUntilAsync(
                () => session.State == OpenCodeSessionState.Ready,
                TimeSpan.FromSeconds(3));

            var secondGate = server.DelayNextPromptAsyncRequest();
            var secondSubmitTask = session.SubmitAsync(secondPromptText);
            try
            {
                await secondGate.Started.WaitAsync(TimeSpan.FromSeconds(3));
                Assert.NotNull(server.LastPromptBodyJson);
                using (var prompt = JsonDocument.Parse(server.LastPromptBodyJson!))
                {
                    secondOptimisticMessageId = prompt.RootElement.GetProperty("messageID").GetString();
                }

                Assert.False(string.IsNullOrWhiteSpace(secondOptimisticMessageId));

                server.SetMessages(session.SessionId,
                [
                    CreateUserMessageWithTextPartId(firstAuthoritativeMessageId, firstPromptText, "part-late-prior"),
                ]);
                server.PushEvent("session.updated", new { sessionID = session.SessionId });

                await WaitUntilAsync(
                    () => session.Messages.Any(message => string.Equals(message.Id, firstAuthoritativeMessageId, StringComparison.Ordinal))
                        && CountSubmittedPromptRows(session, firstPromptText, firstOptimisticMessageId!, firstAuthoritativeMessageId) == 1,
                    TimeSpan.FromSeconds(3));

                Assert.DoesNotContain(session.Messages, message => string.Equals(message.Id, firstOptimisticMessageId, StringComparison.Ordinal));

                PushUserMessageUpdatedWithoutParts(server, session.SessionId, secondAuthoritativeMessageId);

                var aliasDeadline = DateTime.UtcNow + TimeSpan.FromSeconds(3);
                while (DateTime.UtcNow < aliasDeadline
                       && !HasPendingPromptAliasDiagnostic(session, secondAuthoritativeMessageId, "accepted:parts-not-ready"))
                {
                    await Task.Delay(50);
                }

                var aliasEvents = string.Join(
                    "; ",
                    session.ExportDiagnosticSnapshot().Events
                        .Where(entry => entry.Kind == "pending-prompt-alias")
                        .Select(entry => $"{entry.Action}:{entry.MessageId}"));
                Assert.True(
                    HasPendingPromptAliasDiagnostic(session, secondAuthoritativeMessageId, "accepted:parts-not-ready"),
                    $"The second provisional alias was not accepted. Alias events: {aliasEvents}.");

                Assert.Contains(session.Messages, message => string.Equals(message.Id, secondOptimisticMessageId, StringComparison.Ordinal));
                Assert.Equal(1, CountSubmittedPromptRows(session, firstPromptText, firstOptimisticMessageId!, firstAuthoritativeMessageId));
                Assert.DoesNotContain(session.ExportDiagnosticSnapshot().Events, entry =>
                    entry.Kind == "pending-prompt-alias"
                    && entry.Action == "rejected:provisional-already-active"
                    && entry.MessageId == secondAuthoritativeMessageId);
            }
            finally
            {
                secondGate.Release();
            }

            await secondSubmitTask;
        }
        finally
        {
            firstGate.Release();
        }
    }

    [Fact]
    public async Task SubmittedPromptProvisionalAliasClearsWhenProvisionalMessageIsRemoved()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var gate = server.DelayNextPromptAsyncRequest();
        const string promptText = "removed provisional message prompt";
        const string removedAuthoritativeMessageId = "msg_authoritative_removed_provisional_prompt";
        const string replacementAuthoritativeMessageId = "msg_authoritative_replacement_after_message_removed_prompt";

        var submitTask = session.SubmitAsync(promptText);
        try
        {
            await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));
            PushUserMessageUpdatedWithoutParts(server, session.SessionId, removedAuthoritativeMessageId);

            await WaitUntilAsync(
                () => HasPendingPromptAliasDiagnostic(session, removedAuthoritativeMessageId, "accepted:parts-not-ready"),
                TimeSpan.FromSeconds(3));

            server.PushEvent("message.removed", new
            {
                sessionID = session.SessionId,
                messageID = removedAuthoritativeMessageId,
            });
            PushUserMessageUpdatedWithoutParts(server, session.SessionId, replacementAuthoritativeMessageId);

            await WaitUntilAsync(
                () => HasPendingPromptAliasDiagnostic(session, replacementAuthoritativeMessageId, "accepted:parts-not-ready"),
                TimeSpan.FromSeconds(3));

            Assert.DoesNotContain(session.ExportDiagnosticSnapshot().Events, entry =>
                entry.Kind == "pending-prompt-alias"
                && entry.Action == "rejected:provisional-already-active"
                && entry.MessageId == replacementAuthoritativeMessageId);
        }
        finally
        {
            gate.Release();
        }

        await submitTask;
    }

    [Fact]
    public async Task SubmittedPromptProvisionalAliasClearsWhenProvisionalPartIsRemoved()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var gate = server.DelayNextPromptAsyncRequest();
        const string promptText = "removed provisional part prompt";
        const string fileTarget = "file:///repo/src/RemovedPart.cs";
        const string fileMimeType = "text/plain";
        const string fileName = "RemovedPart.cs";
        const string removedAuthoritativeMessageId = "msg_authoritative_removed_part_prompt";
        const string replacementAuthoritativeMessageId = "msg_authoritative_replacement_after_part_removed_prompt";

        var submitTask = ((IOpenCodePromptSubmissionSession)session).SubmitAsync(new OpenCodePromptSubmission(string.Empty, Array.Empty<OpenCodePromptAttachment>())
        {
            Parts = new OpenCodePromptPart[]
            {
                new OpenCodePromptTextPart(promptText),
                new OpenCodePromptFilePart(fileTarget, fileMimeType, fileName),
            },
        });

        try
        {
            await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));
            PushUserMessageUpdatedWithoutParts(server, session.SessionId, removedAuthoritativeMessageId);
            await WaitUntilAsync(
                () => HasPendingPromptAliasDiagnostic(session, removedAuthoritativeMessageId, "accepted:parts-not-ready"),
                TimeSpan.FromSeconds(3));
            server.PushEvent("message.part.updated", new
            {
                sessionID = session.SessionId,
                part = new
                {
                    id = "part-10",
                    messageID = removedAuthoritativeMessageId,
                    type = "text",
                    text = promptText,
                },
            });

            await WaitUntilAsync(
                () => HasPendingPromptAliasDiagnostic(session, removedAuthoritativeMessageId, "accepted:part"),
                TimeSpan.FromSeconds(3));

            server.PushEvent("message.part.removed", new
            {
                sessionID = session.SessionId,
                messageID = removedAuthoritativeMessageId,
                partID = "part-10",
            });
            PushUserMessageUpdatedWithoutParts(server, session.SessionId, replacementAuthoritativeMessageId);

            await WaitUntilAsync(
                () => HasPendingPromptAliasDiagnostic(session, replacementAuthoritativeMessageId, "accepted:parts-not-ready"),
                TimeSpan.FromSeconds(3));

            Assert.DoesNotContain(session.ExportDiagnosticSnapshot().Events, entry =>
                entry.Kind == "pending-prompt-alias"
                && entry.Action == "rejected:provisional-already-active"
                && entry.MessageId == replacementAuthoritativeMessageId);
        }
        finally
        {
            gate.Release();
        }

        await submitTask;
    }

    [Fact]
    public async Task SubmittedPromptPartialStructuredPartsDoNotExposeDuplicatePrompt()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var gate = server.DelayNextPromptAsyncRequest();
        const string promptText = "Review ";
        const string fileTarget = "file:///repo/src/App.cs";
        const string fileMimeType = "text/plain";
        const string fileName = "App.cs";
        const string authoritativeMessageId = "msg_authoritative_partial_structured_prompt";
        string? optimisticMessageId = null;
        var maxPromptRows = 0;

        session.Changed += (_, args) =>
        {
            if (!args.HasChange(OpenCodeSessionChangeKind.Transcript) || string.IsNullOrWhiteSpace(optimisticMessageId))
            {
                return;
            }

            maxPromptRows = Math.Max(maxPromptRows, CountSubmittedPromptRows(session, promptText, optimisticMessageId, authoritativeMessageId));
        };

        var submitTask = ((IOpenCodePromptSubmissionSession)session).SubmitAsync(new OpenCodePromptSubmission(string.Empty, Array.Empty<OpenCodePromptAttachment>())
        {
            Parts = new OpenCodePromptPart[]
            {
                new OpenCodePromptTextPart(promptText),
                new OpenCodePromptFilePart(fileTarget, fileMimeType, fileName),
            },
        });

        try
        {
            await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.NotNull(server.LastPromptBodyJson);
            using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
            optimisticMessageId = prompt.RootElement.GetProperty("messageID").GetString();
            Assert.False(string.IsNullOrWhiteSpace(optimisticMessageId));
            maxPromptRows = Math.Max(maxPromptRows, CountSubmittedPromptRows(session, promptText, optimisticMessageId!, authoritativeMessageId));

            server.PushEvent("message.updated", new
            {
                sessionID = session.SessionId,
                info = new
                {
                    id = authoritativeMessageId,
                    role = "user",
                    time = new
                    {
                        created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                    },
                },
            });
            await WaitUntilAsync(
                () => HasPendingPromptAliasDiagnostic(session, authoritativeMessageId, "accepted:parts-not-ready"),
                TimeSpan.FromSeconds(3));
            server.PushEvent("message.part.updated", new
            {
                sessionID = session.SessionId,
                part = new
                {
                    id = "part-10",
                    messageID = authoritativeMessageId,
                    type = "text",
                    text = promptText,
                },
            });

            await WaitUntilAsync(
                () => session.ExportDiagnosticSnapshot().Events.Any(entry => entry.Kind == "pending-prompt-alias" && entry.Action == "accepted:part"),
                TimeSpan.FromSeconds(3));

            Assert.Equal(1, CountSubmittedPromptRows(session, promptText, optimisticMessageId!, authoritativeMessageId));
            Assert.Contains(session.Messages, message => string.Equals(message.Id, optimisticMessageId, StringComparison.Ordinal));
            Assert.DoesNotContain(session.Messages, message => string.Equals(message.Id, authoritativeMessageId, StringComparison.Ordinal));

            server.PushEvent("message.part.updated", new
            {
                sessionID = session.SessionId,
                part = new
                {
                    id = "part-20",
                    messageID = authoritativeMessageId,
                    type = "file",
                    url = fileTarget,
                    mime = fileMimeType,
                    filename = fileName,
                },
            });

            await WaitUntilAsync(
                () => session.Messages.Any(message => string.Equals(message.Id, authoritativeMessageId, StringComparison.Ordinal))
                    && CountStructuredTextFileUserMessages(session, promptText, fileTarget, fileMimeType, fileName) == 1,
                TimeSpan.FromSeconds(3));

            maxPromptRows = Math.Max(maxPromptRows, CountSubmittedPromptRows(session, promptText, optimisticMessageId!, authoritativeMessageId));
            Assert.Equal(1, maxPromptRows);
            Assert.DoesNotContain(session.Messages, message => string.Equals(message.Id, optimisticMessageId, StringComparison.Ordinal));
            Assert.Contains(session.Messages, message => string.Equals(message.Id, authoritativeMessageId, StringComparison.Ordinal));
        }
        finally
        {
            gate.Release();
        }

        await submitTask;
    }

    [Fact]
    public async Task SubmittedPromptPartialRefreshPreservesNonLexicalPartIdsForLaterSseUpdates()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var gate = server.DelayNextPromptAsyncRequest();
        const string promptText = "Review nonlexical ";
        const string updatedPromptText = "Review nonlexical updated ";
        const string fileTarget = "file:///repo/src/NonLexical.cs";
        const string fileMimeType = "text/plain";
        const string fileName = "NonLexical.cs";
        const string authoritativeMessageId = "msg_authoritative_nonlexical_structured_prompt";
        string? optimisticMessageId = null;
        var maxPromptRows = 0;

        session.Changed += (_, args) =>
        {
            if (!args.HasChange(OpenCodeSessionChangeKind.Transcript) || string.IsNullOrWhiteSpace(optimisticMessageId))
            {
                return;
            }

            maxPromptRows = Math.Max(maxPromptRows, CountSubmittedPromptRows(session, promptText, optimisticMessageId, authoritativeMessageId));
        };

        var submitTask = ((IOpenCodePromptSubmissionSession)session).SubmitAsync(new OpenCodePromptSubmission(string.Empty, Array.Empty<OpenCodePromptAttachment>())
        {
            Parts = new OpenCodePromptPart[]
            {
                new OpenCodePromptTextPart(promptText),
                new OpenCodePromptFilePart(fileTarget, fileMimeType, fileName),
            },
        });

        try
        {
            await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.NotNull(server.LastPromptBodyJson);
            using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
            optimisticMessageId = prompt.RootElement.GetProperty("messageID").GetString();
            Assert.False(string.IsNullOrWhiteSpace(optimisticMessageId));
            maxPromptRows = Math.Max(maxPromptRows, CountSubmittedPromptRows(session, promptText, optimisticMessageId!, authoritativeMessageId));

            server.SetMessages(session.SessionId, [CreateUserMessageWithTextPartId(authoritativeMessageId, promptText, "z-text")]);
            await InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.Transcript, CancellationToken.None);

            await WaitUntilAsync(
                () => session.ExportDiagnosticSnapshot().Events.Any(entry => entry.Kind == "pending-prompt-alias" && entry.Action == "accepted:partial-parts"),
                TimeSpan.FromSeconds(3));

            Assert.Equal(1, CountSubmittedPromptRows(session, promptText, optimisticMessageId!, authoritativeMessageId));
            Assert.Contains(session.Messages, message => string.Equals(message.Id, optimisticMessageId, StringComparison.Ordinal));
            Assert.DoesNotContain(session.Messages, message => string.Equals(message.Id, authoritativeMessageId, StringComparison.Ordinal));

            server.PushEvent("message.part.updated", new
            {
                sessionID = session.SessionId,
                part = new
                {
                    id = "a-file",
                    messageID = authoritativeMessageId,
                    type = "file",
                    url = fileTarget,
                    mime = fileMimeType,
                    filename = fileName,
                },
            });

            await WaitUntilAsync(
                () => session.Messages.Any(message => string.Equals(message.Id, authoritativeMessageId, StringComparison.Ordinal))
                    && CountStructuredTextFileUserMessages(session, promptText, fileTarget, fileMimeType, fileName) == 1,
                TimeSpan.FromSeconds(3));

            server.PushEvent("message.part.updated", new
            {
                sessionID = session.SessionId,
                part = new
                {
                    id = "z-text",
                    messageID = authoritativeMessageId,
                    type = "text",
                    text = updatedPromptText,
                },
            });

            await WaitUntilAsync(
                () => session.Messages.Any(message => string.Equals(message.Id, authoritativeMessageId, StringComparison.Ordinal)
                    && message.Parts.Count == 2
                    && message.Parts[0] is OpenCodeTextMessagePart textPart
                    && string.Equals(textPart.Text, updatedPromptText, StringComparison.Ordinal)
                    && message.Parts[1] is OpenCodeFileMessagePart filePart
                    && string.Equals(filePart.Target, fileTarget, StringComparison.Ordinal)),
                TimeSpan.FromSeconds(3));

            maxPromptRows = Math.Max(maxPromptRows, CountSubmittedPromptRows(session, promptText, optimisticMessageId!, authoritativeMessageId));
            Assert.Equal(1, maxPromptRows);
            Assert.DoesNotContain(session.Messages, message => string.Equals(message.Id, optimisticMessageId, StringComparison.Ordinal));
            var authoritativeMessage = Assert.Single(session.Messages, message => string.Equals(message.Id, authoritativeMessageId, StringComparison.Ordinal));
            Assert.Equal(2, authoritativeMessage.Parts.Count);
        }
        finally
        {
            gate.Release();
        }

        await submitTask;
    }

    [Fact]
    public async Task SubmittedPromptDoesNotDuplicateWhenSseContainsEquivalentStructuredTextFilePromptWhileRequestIsPending()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var gate = server.DelayNextPromptAsyncRequest();
        const string promptText = "Review ";
        const string fileTarget = "file:///repo/src/App.cs";
        const string fileMimeType = "text/plain";
        const string fileName = "App.cs";
        const string authoritativeMessageId = "msg_authoritative_sse_structured_prompt";
        var maxPromptCount = 0;

        session.Changed += (_, args) =>
        {
            if (args.HasChange(OpenCodeSessionChangeKind.Transcript))
            {
                maxPromptCount = Math.Max(
                    maxPromptCount,
                    CountStructuredTextFileUserMessages(session, promptText, fileTarget, fileMimeType, fileName));
            }
        };

        var submitTask = ((IOpenCodePromptSubmissionSession)session).SubmitAsync(new OpenCodePromptSubmission(string.Empty, Array.Empty<OpenCodePromptAttachment>())
        {
            Parts = new OpenCodePromptPart[]
            {
                new OpenCodePromptTextPart(promptText),
                new OpenCodePromptFilePart(fileTarget, fileMimeType, fileName),
            },
        });

        try
        {
            await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.NotNull(server.LastPromptBodyJson);
            using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
            var optimisticMessageId = prompt.RootElement.GetProperty("messageID").GetString();
            Assert.False(string.IsNullOrWhiteSpace(optimisticMessageId));
            maxPromptCount = Math.Max(
                maxPromptCount,
                CountStructuredTextFileUserMessages(session, promptText, fileTarget, fileMimeType, fileName));
            PushStructuredTextFileUserMessageEvents(
                server,
                session.SessionId,
                authoritativeMessageId,
                promptText,
                fileTarget,
                fileMimeType,
                fileName);

            await WaitUntilAsync(
                () => session.Messages.Any(message => string.Equals(message.Id, authoritativeMessageId, StringComparison.Ordinal))
                    && CountStructuredTextFileUserMessages(session, promptText, fileTarget, fileMimeType, fileName) == 1,
                TimeSpan.FromSeconds(3));

            maxPromptCount = Math.Max(
                maxPromptCount,
                CountStructuredTextFileUserMessages(session, promptText, fileTarget, fileMimeType, fileName));
            Assert.Equal(1, maxPromptCount);
            Assert.DoesNotContain(session.Messages, message => string.Equals(message.Id, optimisticMessageId, StringComparison.Ordinal));
            Assert.Contains(session.Messages, message => string.Equals(message.Id, authoritativeMessageId, StringComparison.Ordinal));
        }
        finally
        {
            gate.Release();
        }

        await submitTask;
    }

    [Fact]
    public async Task SubmittedPromptAcceptedWithDifferentIdSurvivesFailedPromptPost()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        server.FailNextPrompt();
        var gate = server.DelayNextPromptAsyncRequest();
        const string promptText = "accepted different id before failure";
        const string authoritativeMessageId = "msg_authoritative_failed_prompt";

        var submitTask = session.SubmitAsync(promptText);
        try
        {
            await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.NotNull(server.LastPromptBodyJson);
            using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
            var optimisticMessageId = prompt.RootElement.GetProperty("messageID").GetString();
            Assert.False(string.IsNullOrWhiteSpace(optimisticMessageId));

            PushUserMessageEvents(server, session.SessionId, authoritativeMessageId, promptText);
            await WaitUntilAsync(
                () => session.Messages.Any(message => string.Equals(message.Id, authoritativeMessageId, StringComparison.Ordinal))
                    && CountUserMessagesWithText(session, promptText) == 1,
                TimeSpan.FromSeconds(3));

            gate.Release();
            await Assert.ThrowsAnyAsync<Exception>(async () => await submitTask);

            Assert.Equal(1, CountUserMessagesWithText(session, promptText));
            Assert.Contains(session.Messages, message => string.Equals(message.Id, authoritativeMessageId, StringComparison.Ordinal));
            Assert.DoesNotContain(session.Messages, message => string.Equals(message.Id, optimisticMessageId, StringComparison.Ordinal));
        }
        finally
        {
            gate.Release();
        }
    }

    [Fact]
    public async Task SubmittedPromptSameTextHistoryDoesNotCoalesceWithPendingSubmit()
    {
        using var server = new FakeOpenCodeServer();
        const string promptText = "repeatable pending prompt";
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg_history_same_text", promptText),
            server.CreateAssistantMessage("msg_history_answer", "done", "msg_history_same_text"),
        ]);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(
            () => CountUserMessagesWithText(session, promptText) == 1,
            TimeSpan.FromSeconds(3));
        var gate = server.DelayNextPromptAsyncRequest();
        const string authoritativeMessageId = "msg_authoritative_repeat_prompt";
        var maxPromptCount = CountUserMessagesWithText(session, promptText);

        session.Changed += (_, args) =>
        {
            if (args.HasChange(OpenCodeSessionChangeKind.Transcript))
            {
                maxPromptCount = Math.Max(maxPromptCount, CountUserMessagesWithText(session, promptText));
            }
        };

        var submitTask = session.SubmitAsync(promptText);
        try
        {
            await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));
            maxPromptCount = Math.Max(maxPromptCount, CountUserMessagesWithText(session, promptText));
            server.SetMessages(session.SessionId,
            [
                server.CreateUserMessage("msg_history_same_text", promptText),
                server.CreateAssistantMessage("msg_history_answer", "done", "msg_history_same_text"),
                server.CreateUserMessage(authoritativeMessageId, promptText),
            ]);
            await InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.Transcript, CancellationToken.None);

            await WaitUntilAsync(
                () => session.Messages.Any(message => string.Equals(message.Id, authoritativeMessageId, StringComparison.Ordinal))
                    && CountUserMessagesWithText(session, promptText) == 2,
                TimeSpan.FromSeconds(3));

            maxPromptCount = Math.Max(maxPromptCount, CountUserMessagesWithText(session, promptText));
            Assert.Equal(2, maxPromptCount);
            Assert.Contains(session.Messages, message => string.Equals(message.Id, "msg_history_same_text", StringComparison.Ordinal));
            Assert.Contains(session.Messages, message => string.Equals(message.Id, authoritativeMessageId, StringComparison.Ordinal));
        }
        finally
        {
            gate.Release();
        }

        await submitTask;
    }

    [Fact]
    public async Task SubmittedPromptSameTextHistoryOnlyRefreshDoesNotCoalescePendingSubmit()
    {
        using var server = new FakeOpenCodeServer();
        const string promptText = "repeatable stale history prompt";
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg_history_only_same_text", promptText),
            server.CreateAssistantMessage("msg_history_only_answer", "done", "msg_history_only_same_text"),
        ]);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(
            () => CountUserMessagesWithText(session, promptText) == 1,
            TimeSpan.FromSeconds(3));
        var gate = server.DelayNextPromptAsyncRequest();

        var submitTask = session.SubmitAsync(promptText);
        try
        {
            await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));
            await WaitUntilAsync(
                () => CountUserMessagesWithText(session, promptText) == 2,
                TimeSpan.FromSeconds(3));

            var completedRefreshesBeforeStaleRefresh = session.ExportDiagnosticSnapshot().Refreshes.Count(entry => entry.Phase == "complete");
            server.SetMessages(session.SessionId,
            [
                server.CreateUserMessage("msg_history_only_same_text", promptText),
                server.CreateAssistantMessage("msg_history_only_answer", "done", "msg_history_only_same_text"),
            ]);
            server.PushEvent("session.updated", new
            {
                sessionID = session.SessionId,
            });

            await WaitUntilAsync(
                () => session.ExportDiagnosticSnapshot().Refreshes.Count(entry => entry.Phase == "complete") > completedRefreshesBeforeStaleRefresh,
                TimeSpan.FromSeconds(3));
            Assert.Equal(2, CountUserMessagesWithText(session, promptText));
        }
        finally
        {
            gate.Release();
        }

        await submitTask;
    }

    [Fact]
    public async Task SubmittedPromptSameTextHistorySseReplayDoesNotCoalescePendingSubmit()
    {
        using var server = new FakeOpenCodeServer();
        const string promptText = "repeatable stale sse history prompt";
        const string historyMessageId = "msg_history_sse_same_text";
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage(historyMessageId, promptText),
            server.CreateAssistantMessage("msg_history_sse_answer", "done", historyMessageId),
        ]);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(
            () => CountUserMessagesWithText(session, promptText) == 1,
            TimeSpan.FromSeconds(3));
        var gate = server.DelayNextPromptAsyncRequest();

        var submitTask = session.SubmitAsync(promptText);
        try
        {
            await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.NotNull(server.LastPromptBodyJson);
            using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
            var optimisticMessageId = prompt.RootElement.GetProperty("messageID").GetString();
            Assert.False(string.IsNullOrWhiteSpace(optimisticMessageId));
            await WaitUntilAsync(
                () => CountUserMessagesWithText(session, promptText) == 2,
                TimeSpan.FromSeconds(3));

            var staleCreatedAt = DateTimeOffset.UnixEpoch;
            PushUserMessageEvents(server, session.SessionId, historyMessageId, promptText, staleCreatedAt);

            await WaitUntilAsync(
                () => session.Messages.Any(message => string.Equals(message.Id, historyMessageId, StringComparison.Ordinal)
                    && message.CreatedAt == staleCreatedAt),
                TimeSpan.FromSeconds(3));
            Assert.Equal(2, CountUserMessagesWithText(session, promptText));
            Assert.Contains(session.Messages, message => string.Equals(message.Id, optimisticMessageId, StringComparison.Ordinal));
            Assert.Contains(session.Messages, message => string.Equals(message.Id, historyMessageId, StringComparison.Ordinal));
        }
        finally
        {
            gate.Release();
        }

        await submitTask;
    }

    [Fact]
    public async Task SubmittedPromptCancelledAdjacentSameTextSseReplayDoesNotCoalescePendingResubmit()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        const string promptText = "repeatable cancelled stale sse prompt";

        var firstGate = server.DelayNextPromptAsyncRequest();
        var firstSubmitTask = session.SubmitAsync(promptText);
        await firstGate.Started.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.NotNull(server.LastPromptBodyJson);
        using var firstPrompt = JsonDocument.Parse(server.LastPromptBodyJson!);
        var firstMessageId = firstPrompt.RootElement.GetProperty("messageID").GetString();
        Assert.False(string.IsNullOrWhiteSpace(firstMessageId));
        firstGate.Release();
        await firstSubmitTask;

        await session.CancelAsync();
        server.PushEvent("message.removed", new
        {
            sessionID = session.SessionId,
            messageID = firstMessageId,
        });
        server.SetStatus(session.SessionId, new { type = "idle" });
        server.PushCurrentStatusEvent(session.SessionId);
        await WaitUntilAsync(
            () => session.State == OpenCodeSessionState.Ready,
            TimeSpan.FromSeconds(3));

        var secondGate = server.DelayNextPromptAsyncRequest();
        var secondSubmitTask = session.SubmitAsync(promptText);
        try
        {
            await secondGate.Started.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.NotNull(server.LastPromptBodyJson);
            using var secondPrompt = JsonDocument.Parse(server.LastPromptBodyJson!);
            var secondMessageId = secondPrompt.RootElement.GetProperty("messageID").GetString();
            Assert.False(string.IsNullOrWhiteSpace(secondMessageId));
            await WaitUntilAsync(
                () => CountUserMessagesWithText(session, promptText) == 1
                    && session.Messages.LastOrDefault(message => message.Role == OpenCodeMessageRole.User)?.Id == secondMessageId,
                TimeSpan.FromSeconds(3));

            var staleCreatedAt = DateTimeOffset.UnixEpoch;
            PushUserMessageEvents(server, session.SessionId, firstMessageId!, promptText, staleCreatedAt);

            await WaitUntilAsync(
                () => session.ExportDiagnosticSnapshot().Events.Any(entry =>
                    entry.Kind == "pending-prompt-alias"
                    && entry.Action == "rejected:preexisting"
                    && entry.MessageId == firstMessageId),
                TimeSpan.FromSeconds(3));
            Assert.Contains(session.Messages, message => string.Equals(message.Id, secondMessageId, StringComparison.Ordinal));
        }
        finally
        {
            secondGate.Release();
        }

        await secondSubmitTask;
    }

    [Fact]
    public async Task SubmittedPromptCancelMarksPromptCancelledWhenCallerTokenCancelsAfterAbortSucceeds()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        const string firstPromptText = "cancelled prompt can be replaced";
        const string secondPromptText = "replacement prompt after cancellation";

        await session.SubmitAsync(firstPromptText);
        await WaitUntilAsync(
            () => session.State == OpenCodeSessionState.Running
                && CountUserMessagesWithText(session, firstPromptText) == 1,
            TimeSpan.FromSeconds(3));
        Assert.NotNull(server.LastPromptBodyJson);
        using var firstPrompt = JsonDocument.Parse(server.LastPromptBodyJson!);
        var firstPromptMessageId = firstPrompt.RootElement.GetProperty("messageID").GetString();
        Assert.False(string.IsNullOrWhiteSpace(firstPromptMessageId));

        var stateLock = GetStateLock(session);
        await stateLock.WaitAsync();
        var stateLockHeld = true;
        using var cancellation = new CancellationTokenSource();
        try
        {
            var cancelTask = session.CancelAsync(cancellation.Token);
            await Task.Delay(100);
            Assert.False(cancelTask.IsCompleted);
            Assert.Equal(0, server.AbortRequestCount);

            stateLock.Release();
            stateLockHeld = false;
            await WaitUntilAsync(
                () => server.AbortRequestCount == 1,
                TimeSpan.FromSeconds(3));
            cancellation.Cancel();
            await cancelTask;
        }
        catch
        {
            if (stateLockHeld)
            {
                stateLock.Release();
            }

            throw;
        }

        server.PushEvent("message.removed", new
        {
            sessionID = session.SessionId,
            messageID = firstPromptMessageId,
        });
        server.SetStatus(session.SessionId, new { type = "idle" });
        server.PushCurrentStatusEvent(session.SessionId);
        await WaitUntilAsync(
            () => session.State == OpenCodeSessionState.Ready,
            TimeSpan.FromSeconds(3));

        var secondGate = server.DelayNextPromptAsyncRequest();
        var submitTask = session.SubmitAsync(secondPromptText);
        try
        {
            await secondGate.Started.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.Equal(1, CountUserMessagesWithText(session, secondPromptText));
        }
        finally
        {
            secondGate.Release();
        }

        await submitTask;
    }

    [Fact]
    public async Task SubmittedPromptCancelSettlesWhenSidecarReportsMessageAborted()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();

        await session.SubmitAsync("cancel selected runner");
        await WaitUntilAsync(() => session.State == OpenCodeSessionState.Running, TimeSpan.FromSeconds(3));

        await session.CancelAsync();
        Assert.Equal(OpenCodeSessionState.Cancelling, session.State);

        server.PushEvent("session.error", new
        {
            sessionID = session.SessionId,
            error = new
            {
                name = "MessageAbortedError",
                data = new { message = "Aborted" },
            },
        });

        await WaitUntilAsync(() => session.State == OpenCodeSessionState.Ready, TimeSpan.FromSeconds(3));
        Assert.Null(session.LastError);
    }

    [Fact]
    public async Task CallerCancellationBeforePostCommitPreventsPromptSubmission()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => session.SubmitAsync("cancel me", cancellation.Token));

        Assert.Equal(0, server.CountRequests($"/session/{session.SessionId}/prompt_async"));
        Assert.DoesNotContain(session.Messages, message =>
            message.Role == OpenCodeMessageRole.User
            && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "cancel me"));
    }

    [Fact]
    public async Task StructuredPromptPartsAppearBeforePromptAsyncReturns()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var gate = server.DelayNextPromptAsyncRequest();

        var submitTask = ((IOpenCodePromptSubmissionSession)session).SubmitAsync(new OpenCodePromptSubmission(string.Empty, Array.Empty<OpenCodePromptAttachment>())
        {
            Parts = new OpenCodePromptPart[]
            {
                new OpenCodePromptTextPart("Review "),
                new OpenCodePromptFilePart("file:///repo/src/App.cs", "text/plain", "App.cs"),
            },
        });

        try
        {
            await WaitUntilAsync(
                () => session.Messages.Any(message =>
                    message.Role == OpenCodeMessageRole.User
                    && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "Review ")
                    && message.Parts.OfType<OpenCodeFileMessagePart>().Any(part =>
                        part.Target == "file:///repo/src/App.cs"
                        && part.MimeType == "text/plain"
                        && part.FileName == "App.cs")),
                TimeSpan.FromSeconds(3));
            Assert.False(submitTask.IsCompleted);
        }
        finally
        {
            gate.Release();
        }

        await submitTask;
    }

    [Fact]
    public async Task MessagePartDeltaAppliesWhileRefreshMessageFetchIsStalled()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-user", "stream"),
            server.CreateAssistantMessage("msg-assistant", "Hel", "msg-user"),
        ]);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(
            () => session.Messages.Any(message =>
                message.Id == "msg-assistant"
                && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "Hel")),
            TimeSpan.FromSeconds(3));

        var descriptor = server.CreateArchiveDescriptor(
            "archive-1",
            "archive-revision-1",
            "marker-1",
            "msg-assistant",
            "msg-user",
            [server.CreateUserMessage("msg-user", "stream")]);
        server.SetMessages(server.SessionId, [server.CreateAssistantMessage("msg-assistant", "Hel", "msg-user")]);
        server.SetTranscriptWindowDescriptors(descriptor);
        var gate = server.DelayNextMessageRefreshRequest();
        var refreshTask = InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.Transcript, CancellationToken.None);
        try
        {
            await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));
            server.PushEvent("message.part.delta", new
            {
                sessionID = session.SessionId,
                messageID = "msg-assistant",
                partID = "0",
                field = "text",
                delta = "lo",
            });

            await WaitUntilAsync(
                () => session.Messages.Any(message =>
                    message.Id == "msg-assistant"
                    && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "Hello")),
                TimeSpan.FromSeconds(3));
            gate.Release();
            await refreshTask;
            Assert.Contains(session.Messages, message =>
                message.Id == "msg-assistant"
                && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "Hello"));
            Assert.Contains(session.Messages, message => message.Id == "msg-user");
            Assert.Equal(OpenCodeTranscriptWindowStatus.Stale, session.TranscriptWindow.Status);
            Assert.Equal(descriptor, Assert.Single(session.TranscriptWindow.ArchiveDescriptors));
        }
        finally
        {
            gate.Release();
        }
    }

    [Fact]
    public async Task MultiplePartDeltasSurviveStaleShortRefreshAfterMessageFetchIsStalled()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-user", "stream"),
            server.CreateAssistantMessage("msg-assistant", "H", "msg-user"),
        ]);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(
            () => session.Messages.Any(message =>
                message.Id == "msg-assistant"
                && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "H")),
            TimeSpan.FromSeconds(3));

        var gate = server.DelayNextMessageRefreshRequest();
        var refreshTask = InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.Transcript, CancellationToken.None);

        try
        {
            await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));
            foreach (var delta in new[] { "e", "l", "l", "o" })
            {
                server.PushEvent("message.part.delta", new
                {
                    sessionID = session.SessionId,
                    messageID = "msg-assistant",
                    partID = "0",
                    field = "text",
                    delta,
                });
            }

            await WaitUntilAsync(
                () => session.Messages.Any(message =>
                    message.Id == "msg-assistant"
                    && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "Hello")),
                TimeSpan.FromSeconds(3));
            gate.Release();
            await refreshTask;
            Assert.Contains(session.Messages, message =>
                message.Id == "msg-assistant"
                && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "Hello"));
        }
        finally
        {
            gate.Release();
        }
    }

    [Fact]
    public async Task StaleRefreshDoesNotReintroduceLiveMessageOrPartRemovals()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-user", "remove message"),
            server.CreateAssistantMessage("msg-part", "remove part", "msg-user"),
        ]);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(
            () => session.Messages.Any(message => message.Id == "msg-user")
                && session.Messages.Any(message =>
                    message.Id == "msg-part"
                    && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "remove part")),
            TimeSpan.FromSeconds(3));

        var gate = server.DelayNextMessageRefreshRequest();
        var refreshTask = InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.Transcript, CancellationToken.None);

        try
        {
            await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));
            server.PushEvent("message.part.removed", new
            {
                sessionID = session.SessionId,
                messageID = "msg-part",
                partID = "0",
            });
            server.PushEvent("message.removed", new
            {
                sessionID = session.SessionId,
                messageID = "msg-user",
            });

            await WaitUntilAsync(
                () => session.Messages.All(message => message.Id != "msg-user")
                    && session.Messages.Any(message =>
                        message.Id == "msg-part"
                        && !message.Parts.OfType<OpenCodeTextMessagePart>().Any()),
                TimeSpan.FromSeconds(3));
            gate.Release();
            await refreshTask;
            Assert.DoesNotContain(session.Messages, message => message.Id == "msg-user");
            Assert.Contains(session.Messages, message =>
                message.Id == "msg-part"
                && !message.Parts.OfType<OpenCodeTextMessagePart>().Any());
        }
        finally
        {
            gate.Release();
        }
    }

    [Fact]
    public async Task MessageUpdatedDoesNotClearSameMessagePartRemovalTombstoneForStaleRefresh()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-user", "remove then update"),
            server.CreateAssistantMessage("msg-assistant", "removed text", "msg-user"),
        ]);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(
            () => session.Messages.Any(message =>
                message.Id == "msg-assistant"
                && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "removed text")),
            TimeSpan.FromSeconds(3));

        var gate = server.DelayNextMessageRefreshRequest();
        var refreshTask = InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.Transcript, CancellationToken.None);

        try
        {
            await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));
            server.PushEvent("message.part.removed", new
            {
                sessionID = session.SessionId,
                messageID = "msg-assistant",
                partID = "0",
            });

            await WaitUntilAsync(
                () => session.Messages.Any(message =>
                    message.Id == "msg-assistant"
                    && !message.Parts.OfType<OpenCodeTextMessagePart>().Any()),
                TimeSpan.FromSeconds(3));
            server.PushEvent("message.updated", new
            {
                sessionID = session.SessionId,
                info = new
                {
                    id = "msg-assistant",
                    role = "assistant",
                    parentID = "msg-user",
                    agent = "reviewer",
                    time = new
                    {
                        created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                    },
                },
            });

            gate.Release();
            await refreshTask;
            Assert.Contains(session.Messages, message =>
                message.Id == "msg-assistant"
                && message.Metadata.Agent == "reviewer"
                && !message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "removed text"));
        }
        finally
        {
            gate.Release();
        }
    }

    [Fact]
    public async Task StaleRefreshDoesNotDropPendingMessageInfoOrNonTextPartUpdates()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-user", "inspect metadata"),
            server.CreateAssistantMessage("msg-assistant", "same text", "msg-user"),
        ]);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(
            () => session.Messages.Any(message =>
                message.Id == "msg-assistant"
                && message.Metadata.Agent == "assistant"
                && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "same text")),
            TimeSpan.FromSeconds(3));

        var gate = server.DelayNextMessageRefreshRequest();
        var refreshTask = InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.Transcript, CancellationToken.None);

        try
        {
            await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));
            server.PushEvent("message.updated", new
            {
                sessionID = session.SessionId,
                info = new
                {
                    id = "msg-assistant",
                    role = "assistant",
                    parentID = "msg-user",
                    agent = "reviewer",
                    time = new
                    {
                        created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                    },
                },
            });
            server.PushEvent("message.part.updated", new
            {
                sessionID = session.SessionId,
                part = new
                {
                    id = "file-1",
                    messageID = "msg-assistant",
                    type = "file",
                    url = "file:///repo/notes.txt",
                    mime = "text/plain",
                    filename = "notes.txt",
                },
            });

            await WaitUntilAsync(
                () => session.Messages.Any(message =>
                    message.Id == "msg-assistant"
                    && message.Metadata.Agent == "reviewer"
                    && message.Parts.OfType<OpenCodeFileMessagePart>().Any(part => part.Target == "file:///repo/notes.txt")),
                TimeSpan.FromSeconds(3));
            gate.Release();
            await refreshTask;

            Assert.Contains(session.Messages, message =>
                message.Id == "msg-assistant"
                && message.Metadata.Agent == "reviewer"
                && message.Parts.OfType<OpenCodeFileMessagePart>().Any(part => part.Target == "file:///repo/notes.txt"));
        }
        finally
        {
            gate.Release();
        }
    }

    [Fact]
    public async Task StaleRefreshDoesNotIntroduceAbsentItemsRemovedByLiveEvents()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-user", "remove absent items"),
            server.CreateAssistantMessage("msg-part", "base", "msg-user"),
        ]);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(
            () => session.Messages.Any(message => message.Id == "msg-part")
                && session.Messages.All(message => message.Id != "msg-late")
                && session.Messages.All(message => !message.Parts.OfType<OpenCodeFileMessagePart>().Any()),
            TimeSpan.FromSeconds(3));

        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-user", "remove absent items"),
            new
            {
                info = new
                {
                    id = "msg-part",
                    role = "assistant",
                    parentID = "msg-user",
                    agent = "assistant",
                    time = new
                    {
                        created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                    },
                },
                parts = new object[]
                {
                    new
                    {
                        id = "0",
                        type = "text",
                        text = "base",
                    },
                    new
                    {
                        id = "file-1",
                        type = "file",
                        url = "file:///repo/stale.txt",
                        mime = "text/plain",
                        filename = "stale.txt",
                    },
                },
            },
            server.CreateAssistantMessage("msg-late", "stale message", "msg-user"),
        ]);
        var gate = server.DelayNextMessageRefreshRequest();
        var refreshTask = InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.Transcript, CancellationToken.None);

        try
        {
            await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));
            var diagnosticSequenceBeforeRemovals = session.ExportDiagnosticSnapshot().Events.Select(entry => entry.Sequence).DefaultIfEmpty().Max();
            server.PushEvent("message.part.removed", new
            {
                sessionID = session.SessionId,
                messageID = "msg-part",
                partID = "file-1",
            });
            server.PushEvent("message.removed", new
            {
                sessionID = session.SessionId,
                messageID = "msg-late",
            });

            await WaitUntilAsync(
                () => session.ExportDiagnosticSnapshot().Events.Count(entry =>
                    entry.Sequence > diagnosticSequenceBeforeRemovals
                    && entry.Kind == "refresh"
                    && entry.Action == "queued"
                    && entry.QueuedRefreshKind == OpenCodeSessionChangeKind.Transcript.ToString()) >= 1,
                TimeSpan.FromSeconds(3));

            gate.Release();
            await refreshTask;
            await WaitUntilAsync(
                () => session.Messages.All(message => message.Id != "msg-late")
                    && session.Messages.Any(message =>
                        message.Id == "msg-part"
                        && !message.Parts.OfType<OpenCodeFileMessagePart>().Any(part => part.Target == "file:///repo/stale.txt")),
                TimeSpan.FromSeconds(3));
            Assert.DoesNotContain(session.Messages, message => message.Id == "msg-late");
            Assert.Contains(session.Messages, message =>
                message.Id == "msg-part"
                && !message.Parts.OfType<OpenCodeFileMessagePart>().Any(part => part.Target == "file:///repo/stale.txt"));
        }
        finally
        {
            gate.Release();
        }
    }

    [Fact]
    public async Task LiveSessionInfoEventFencesOlderInFlightSessionInfoResponse()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        server.SetSessionTitle("STALE TITLE");
        var sessionInfoGate = server.DelayNextSessionInfoRequest();
        var refresh = InvokeRefreshAllAsync(
            session,
            OpenCodeSessionChangeKind.All,
            CancellationToken.None,
            "reconciliation",
            direct: false);

        try
        {
            await sessionInfoGate.Started.WaitAsync(TimeSpan.FromSeconds(3));
            server.SetSessionTitle("LIVE TITLE");
            server.PushEvent("session.updated", new
            {
                sessionID = session.SessionId,
                info = new
                {
                    id = session.SessionId,
                    title = "LIVE TITLE",
                    directory = Path.GetTempPath(),
                },
            });
            await WaitUntilAsync(() => session.Title == "LIVE TITLE", TimeSpan.FromSeconds(3));

            sessionInfoGate.Release();
            await refresh.WaitAsync(TimeSpan.FromSeconds(3));
            await Task.Delay(250);

            Assert.Equal("LIVE TITLE", session.Title);
        }
        finally
        {
            sessionInfoGate.Release();
        }
    }

    [Fact]
    public async Task StageContextCreatesSessionAndDoesNotSubmitPrompt()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync(createSessionOnStart: false);
        var stagedSession = Assert.IsAssignableFrom<IOpenCodeStagedContextSession>(session);
        var stagedStatusSession = Assert.IsAssignableFrom<IOpenCodeStagedContextStatusSession>(session);

        Assert.False(session.Capabilities.SupportsStagedContext);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Unknown, session.Capabilities.StagedContextRouteState);
        Assert.Equal(OpenCodeStagedContextStatus.Empty, stagedStatusSession.StagedContextStatus);

        await stagedSession.StageContextAsync(new OpenCodeStagedContext("hidden provider context")
        {
            Id = "ctx-test",
            Label = "Test context",
        });

        Assert.Equal(server.SessionId, session.SessionId);
        Assert.Equal(1, server.CreateSessionRequestCount);
        Assert.Null(server.LastPromptBodyJson);
        Assert.NotNull(server.LastStagedContextBodyJson);
        using (var staged = JsonDocument.Parse(server.LastStagedContextBodyJson!))
        {
            Assert.Equal("ctx-test", staged.RootElement.GetProperty("id").GetString());
            Assert.Equal("next_prompt", staged.RootElement.GetProperty("mode").GetString());
            Assert.Equal("provider_only", staged.RootElement.GetProperty("visibility").GetString());
            Assert.Equal("once", staged.RootElement.GetProperty("consume").GetString());
            var part = staged.RootElement.GetProperty("parts")[0];
            Assert.Equal("text", part.GetProperty("type").GetString());
            Assert.Equal("hidden provider context", part.GetProperty("text").GetString());
            Assert.Equal("Test context", part.GetProperty("label").GetString());
        }

        Assert.Equal(new OpenCodeStagedContextStatus(1, 23, 6), stagedStatusSession.StagedContextStatus);
        Assert.True(session.Capabilities.SupportsStagedContext);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Supported, session.Capabilities.StagedContextRouteState);

        await session.SubmitAsync("visible user prompt");

        Assert.NotNull(server.LastPromptBodyJson);
        using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
        Assert.Equal("visible user prompt", prompt.RootElement.GetProperty("parts")[0].GetProperty("text").GetString());
        Assert.Equal(new OpenCodeStagedContextStatus(1, 23, 6), stagedStatusSession.StagedContextStatus);
    }

    [Fact]
    public async Task StageContextMismatchedSuccessUsesOneExactSetReconciliation()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync(createSessionOnStart: false);
        var stagedSession = Assert.IsAssignableFrom<IOpenCodeStagedContextSession>(session);
        var stagedStatusSession = Assert.IsAssignableFrom<IOpenCodeStagedContextStatusSession>(session);
        server.ReturnMismatchedStagedContextResponse();

        await stagedSession.StageContextAsync(new OpenCodeStagedContext("exact hidden context")
        {
            Id = "ctx-exact",
            Label = "Exact context",
        });

        Assert.Equal(2, server.CountRequests($"/session/{session.SessionId}/context/stage"));
        Assert.Equal(new OpenCodeStagedContextStatus(1, 20, 5), stagedStatusSession.StagedContextStatus);
    }

    [Fact]
    public async Task StageContextIgnoresCallerCancellationAfterPostCommit()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync(createSessionOnStart: false);
        var stagedSession = Assert.IsAssignableFrom<IOpenCodeStagedContextSession>(session);
        var stagedStatusSession = Assert.IsAssignableFrom<IOpenCodeStagedContextStatusSession>(session);
        var gate = server.DelayNextStagedContextRequest();
        using var cancellation = new CancellationTokenSource();
        var stageTask = stagedSession.StageContextAsync(
            new OpenCodeStagedContext("cancelled after send") { Id = "ctx-cancelled" },
            cancellation.Token);

        await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));
        cancellation.Cancel();
        gate.Release();
        await stageTask;

        Assert.Equal(1, server.CountRequests($"/session/{session.SessionId}/context/stage"));
        Assert.Equal(new OpenCodeStagedContextStatus(1, 20, 5), stagedStatusSession.StagedContextStatus);
        await stagedSession.StageContextAsync(new OpenCodeStagedContext("second exact context") { Id = "ctx-second" });
        Assert.Equal(2, stagedStatusSession.StagedContextStatus.Count);
    }

    [Fact]
    public async Task ClearStagedContextIgnoresCallerCancellationAfterDeleteCommit()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync(createSessionOnStart: false);
        var stagedSession = Assert.IsAssignableFrom<IOpenCodeStagedContextSession>(session);
        var stagedStatusSession = Assert.IsAssignableFrom<IOpenCodeStagedContextStatusSession>(session);
        await stagedSession.StageContextAsync(new OpenCodeStagedContext("clear after send") { Id = "ctx-clear" });
        var gate = server.DelayNextStagedContextRequest();
        using var cancellation = new CancellationTokenSource();
        var clearTask = stagedSession.ClearStagedContextAsync("ctx-clear", cancellation.Token);

        await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));
        cancellation.Cancel();
        gate.Release();
        await clearTask;

        Assert.Equal(1, server.CountRequests($"/session/{session.SessionId}/context/stage/ctx-clear"));
        Assert.Equal(1, server.CountRequests($"/session/{session.SessionId}/context/stage"));
        Assert.Equal(OpenCodeStagedContextStatus.Empty, stagedStatusSession.StagedContextStatus);
    }

    [Fact]
    public async Task AppendVisibleContextCreatesSessionAndDoesNotSubmitAssistantPrompt()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync(createSessionOnStart: false);
        var visibleContextSession = Assert.IsAssignableFrom<IOpenCodeVisibleContextSession>(session);

        Assert.False(session.Capabilities.SupportsVisibleContextHistory);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Unknown, session.Capabilities.VisibleContextHistoryRouteState);

        await visibleContextSession.AppendVisibleContextAsync(new OpenCodeVisibleContext("visible generated context")
        {
            Label = "Test visible context",
        });

        Assert.Equal(server.SessionId, session.SessionId);
        Assert.Equal(1, server.CreateSessionRequestCount);
        Assert.Null(server.LastPromptBodyJson);
        Assert.NotNull(server.LastVisibleContextBodyJson);
        using (var visible = JsonDocument.Parse(server.LastVisibleContextBodyJson!))
        {
            var part = visible.RootElement.GetProperty("parts")[0];
            Assert.Equal("text", part.GetProperty("type").GetString());
            Assert.Equal("visible generated context", part.GetProperty("text").GetString());
            Assert.Equal("Test visible context", part.GetProperty("metadata").GetProperty("label").GetString());
            Assert.True(visible.RootElement.GetProperty("noReply").GetBoolean());
        }

        Assert.True(session.Capabilities.SupportsVisibleContextHistory);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Supported, session.Capabilities.VisibleContextHistoryRouteState);
        var message = Assert.Single(session.Messages);
        Assert.Equal(OpenCodeMessageRole.User, message.Role);
        var text = Assert.IsType<OpenCodeTextMessagePart>(Assert.Single(message.Parts));
        Assert.Equal("visible generated context", text.Text);
    }

    [Fact]
    public async Task AppendVisibleContextFailsClosedWhenRuntimeRouteIsMissing()
    {
        using var server = new FakeOpenCodeServer();
        server.DisableVisibleContextHistoryRoute();
        await using var session = await server.CreateSessionAsync(createSessionOnStart: false);
        var visibleContextSession = Assert.IsAssignableFrom<IOpenCodeVisibleContextSession>(session);

        var error = await Assert.ThrowsAsync<NotSupportedException>(() =>
            visibleContextSession.AppendVisibleContextAsync(new OpenCodeVisibleContext("visible generated context")));

        Assert.Contains("visible context", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.False(session.Capabilities.SupportsVisibleContextHistory);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Unsupported, session.Capabilities.VisibleContextHistoryRouteState);
        Assert.Null(server.LastVisibleContextBodyJson);
    }

    [Fact]
    public async Task AppendVisibleContextTransientFailureDoesNotLatchRouteUnsupported()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync(createSessionOnStart: false);
        var visibleContextSession = Assert.IsAssignableFrom<IOpenCodeVisibleContextSession>(session);

        server.FailNextVisibleContextAppend();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            visibleContextSession.AppendVisibleContextAsync(new OpenCodeVisibleContext("visible generated context")));

        Assert.Contains("status 500", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.False(session.Capabilities.SupportsVisibleContextHistory);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Unknown, session.Capabilities.VisibleContextHistoryRouteState);
    }

    [Fact]
    public async Task AppendVisibleContextMalformedSuccessDoesNotLatchRouteUnsupported()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync(createSessionOnStart: false);
        var visibleContextSession = Assert.IsAssignableFrom<IOpenCodeVisibleContextSession>(session);

        server.ReturnMalformedVisibleContextAppendResponse();

        await Assert.ThrowsAnyAsync<JsonException>(() =>
            visibleContextSession.AppendVisibleContextAsync(new OpenCodeVisibleContext("visible generated context")));

        Assert.False(session.Capabilities.SupportsVisibleContextHistory);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Unknown, session.Capabilities.VisibleContextHistoryRouteState);
    }

    [Fact]
    public async Task ClearStagedContextClearsTrackedStatusAndCallsRuntimeRoute()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync(createSessionOnStart: false);
        var stagedSession = Assert.IsAssignableFrom<IOpenCodeStagedContextSession>(session);
        var stagedStatusSession = Assert.IsAssignableFrom<IOpenCodeStagedContextStatusSession>(session);

        await stagedSession.StageContextAsync(new OpenCodeStagedContext("first hidden context") { Id = "ctx-one" });
        await stagedSession.StageContextAsync(new OpenCodeStagedContext("second hidden context") { Id = "ctx-two" });

        Assert.Equal(2, stagedStatusSession.StagedContextStatus.Count);
        Assert.Null(server.LastPromptBodyJson);

        await stagedSession.ClearStagedContextAsync("ctx-one");

        Assert.Equal($"/session/{session.SessionId}/context/stage/ctx-one", server.LastStagedContextClearPath);
        Assert.Equal(1, stagedStatusSession.StagedContextStatus.Count);
        Assert.True(session.Capabilities.SupportsStagedContext);
        Assert.Null(server.LastPromptBodyJson);

        await stagedSession.ClearStagedContextAsync();

        Assert.Equal($"/session/{session.SessionId}/context/stage", server.LastStagedContextClearPath);
        Assert.Equal(OpenCodeStagedContextStatus.Empty, stagedStatusSession.StagedContextStatus);
        Assert.True(session.Capabilities.SupportsStagedContext);
        Assert.Null(server.LastPromptBodyJson);
    }

    [Fact]
    public async Task ClearStagedContextFailsClosedWhenRuntimeRouteIsMissing()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync(createSessionOnStart: false);
        var stagedSession = Assert.IsAssignableFrom<IOpenCodeStagedContextSession>(session);

        await stagedSession.StageContextAsync(new OpenCodeStagedContext("hidden provider context") { Id = "ctx-test" });
        server.DisableStagedContextRoute();

        var error = await Assert.ThrowsAsync<NotSupportedException>(() => stagedSession.ClearStagedContextAsync("ctx-test"));

        Assert.Contains("staged context", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.False(session.Capabilities.SupportsStagedContext);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Unsupported, session.Capabilities.StagedContextRouteState);
    }

    [Fact]
    public async Task StageContextFailsClosedWhenRuntimeRouteIsMissing()
    {
        using var server = new FakeOpenCodeServer();
        server.DisableStagedContextRoute();
        await using var session = await server.CreateSessionAsync(createSessionOnStart: false);
        var stagedSession = Assert.IsAssignableFrom<IOpenCodeStagedContextSession>(session);

        var error = await Assert.ThrowsAsync<NotSupportedException>(() =>
            stagedSession.StageContextAsync(new OpenCodeStagedContext("hidden provider context")));

        Assert.Contains("staged context", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.False(session.Capabilities.SupportsStagedContext);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Unsupported, session.Capabilities.StagedContextRouteState);
        Assert.Null(server.LastStagedContextBodyJson);
    }

    [Fact]
    public async Task NewConversationClearsActiveStateWithoutCreatingSessionUntilNextSubmit()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-before-new-user", "before new"),
            server.CreateAssistantMessage("msg-before-new-assistant", "old answer"),
        ]);
        await using var session = await server.CreateSessionAsync();

        Assert.Equal(1, server.CreateSessionRequestCount);
        Assert.NotEmpty(session.Messages);
        Assert.True(session.Capabilities.SupportsRuntimeActions);

        await ((IOpenCodeConversationLifecycleSession)session).StartNewConversationAsync();

        Assert.Equal(string.Empty, session.SessionId);
        Assert.Equal(1, server.CreateSessionRequestCount);
        Assert.Equal(OpenCodeSessionState.Ready, session.State);
        Assert.Equal("Runtime ready", session.StatusText);
        Assert.Empty(session.Messages);
        Assert.Empty(session.ToolActivities);
        Assert.Empty(session.WorkBoundaries);
        Assert.Equal(OpenCodeStagedContextStatus.Empty, ((IOpenCodeStagedContextStatusSession)session).StagedContextStatus);
        Assert.False(session.Capabilities.SupportsRuntimeActions);
        Assert.Empty(session.Capabilities.RuntimeActions);

        await session.SubmitAsync("after new");

        Assert.Equal(server.SessionId, session.SessionId);
        Assert.Equal(2, server.CreateSessionRequestCount);
        Assert.NotNull(server.LastPromptBodyJson);
        using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
        Assert.Equal("after new", prompt.RootElement.GetProperty("parts")[0].GetProperty("text").GetString());
    }

    [Fact]
    public async Task NewConversationClearsTrackedStagedContextStatus()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync(createSessionOnStart: false);
        var stagedSession = Assert.IsAssignableFrom<IOpenCodeStagedContextSession>(session);
        var stagedStatusSession = Assert.IsAssignableFrom<IOpenCodeStagedContextStatusSession>(session);

        await stagedSession.StageContextAsync(new OpenCodeStagedContext("hidden provider context") { Id = "ctx-reset" });

        Assert.NotEqual(OpenCodeStagedContextStatus.Empty, stagedStatusSession.StagedContextStatus);

        await ((IOpenCodeConversationLifecycleSession)session).StartNewConversationAsync();

        Assert.Equal(string.Empty, session.SessionId);
        Assert.Equal(OpenCodeStagedContextStatus.Empty, stagedStatusSession.StagedContextStatus);
        Assert.Null(server.LastPromptBodyJson);
    }

    [Fact]
    public async Task FirstCompletedPromptWithoutIdleEventFetchesWorkBoundaryOnNextSessionRefresh()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var gate = server.DelayNextPromptAsyncRequest();
        var submitTask = session.SubmitAsync("first completed prompt without idle");

        try
        {
            await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));

            Assert.NotNull(server.LastPromptBodyJson);
            using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
            var promptMessageId = prompt.RootElement.GetProperty("messageID").GetString();
            Assert.False(string.IsNullOrWhiteSpace(promptMessageId));

            server.SetMessages(session.SessionId,
            [
                server.CreateUserMessage(promptMessageId!, "first completed prompt without idle"),
                server.CreateAssistantMessage("msg-final-live", "done", promptMessageId, "stop"),
            ]);
            server.SetTurnsPayload(session.SessionId, new
            {
                turns = new[]
                {
                    new
                    {
                        id = $"turn:{promptMessageId}",
                        startMessageID = promptMessageId,
                        intermediateMessageIDs = Array.Empty<string>(),
                        compactionBoundaryMessageIDs = Array.Empty<string>(),
                        finalOutputMessageID = "msg-final-live",
                        status = "complete",
                    },
                },
            });
            var windowPath = $"/session/{session.SessionId}/transcript_window";
            var windowRequestsBeforeSubmitCompletion = server.CountRequests(windowPath);

            server.PushEvent("message.updated", new
            {
                sessionID = session.SessionId,
                info = new
                {
                    id = "msg-final-live",
                    role = "assistant",
                    parentID = promptMessageId,
                    finish = "stop",
                    time = new
                    {
                        created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                    },
                },
            });

            await WaitUntilAsync(
                () => session.Messages.Any(message => message.Id == "msg-final-live"),
                TimeSpan.FromSeconds(3));

            gate.Release();
            await submitTask;

            server.PushEvent("session.updated", new { sessionID = session.SessionId });

            await WaitUntilAsync(
                () => session.WorkBoundaries.Count == 1 && session.WorkBoundaries[0].IsComplete,
                TimeSpan.FromSeconds(10));

            Assert.True(server.CountRequests(windowPath) > windowRequestsBeforeSubmitCompletion);
            var boundary = Assert.Single(session.WorkBoundaries);
            Assert.Equal(promptMessageId, boundary.StartMessageId);
            Assert.Equal("msg-final-live", boundary.FinalOutputMessageId);
            Assert.Equal(OpenCodeTranscriptWorkBoundaryStatus.Complete, boundary.Status);
        }
        finally
        {
            gate.Release();
        }
    }

    [Fact]
    public async Task RuntimeExposesCompletedPromptWorkBoundaryAfterFinalAssistantFinishAndIdle()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();

        await session.SubmitAsync("inspect work boundary");

        Assert.NotNull(server.LastPromptBodyJson);
        using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
        var promptMessageId = prompt.RootElement.GetProperty("messageID").GetString();
        Assert.False(string.IsNullOrWhiteSpace(promptMessageId));
        Assert.Empty(session.WorkBoundaries);

        server.SetMessages(session.SessionId,
        [
            server.CreateUserMessage(promptMessageId!, "inspect work boundary"),
            server.CreateAssistantMessage("msg-tool-step", "calling tool", promptMessageId, "tool-calls"),
            server.CreateAssistantMessage("msg-final", "done", promptMessageId, "stop"),
        ]);
        server.SetTurnsPayload(session.SessionId, new
        {
            turns = new[]
            {
                new
                {
                    id = $"turn:{promptMessageId}",
                    startMessageID = promptMessageId,
                    intermediateMessageIDs = new[] { "msg-tool-step" },
                    compactionBoundaryMessageIDs = Array.Empty<string>(),
                    finalOutputMessageID = "msg-final",
                    status = "complete",
                },
            },
        });
        server.SetStatus(session.SessionId, new { type = "idle" });
        server.PushEvent("message.updated", new { sessionID = session.SessionId });
        server.PushEvent("session.idle", new { sessionID = session.SessionId });

        await WaitUntilAfterPushingMessageUpdateAsync(
            server,
            session,
            () => session.WorkBoundaries.Count == 1 && session.WorkBoundaries[0].IsComplete,
            TimeSpan.FromSeconds(10));

        var boundary = Assert.Single(session.WorkBoundaries);
        Assert.Equal(promptMessageId, boundary.StartMessageId);
        Assert.Equal(["msg-tool-step"], boundary.IntermediateMessageIds);
        Assert.Equal("msg-final", boundary.FinalOutputMessageId);
        Assert.Equal(OpenCodeTranscriptWorkBoundaryStatus.Complete, boundary.Status);
    }

    [Fact]
    public async Task RestoredExistingSessionStableRepairFetchesWorkBoundariesForSubsequentCompletedTurns()
    {
        using var server = new FakeOpenCodeServer();
        var existingSessionId = server.SessionId;
        server.SetMessages(existingSessionId,
        [
            server.CreateUserMessage("msg-restored-user", "restore this conversation"),
            server.CreateAssistantMessage("msg-restored-final", "Restored answer", "msg-restored-user", "stop"),
        ]);
        server.SetTurnsPayload(existingSessionId, new { turns = Array.Empty<object>() });
        server.SetStatus(existingSessionId, new { type = "idle" });

        await using var session = await server.CreateSessionAsync(
            existingSessionId: existingSessionId,
            createSessionOnStart: false);
        await WaitUntilAsync(
            () => session.Messages.Any(message => message.Id == "msg-restored-final"),
            TimeSpan.FromSeconds(3));
        Assert.Empty(session.WorkBoundaries);
        var windowRequestsAfterRestore = server.CountRequests($"/session/{existingSessionId}/transcript_window");

        await session.SubmitAsync("first post-restart prompt");
        Assert.NotNull(server.LastPromptBodyJson);
        using var firstPrompt = JsonDocument.Parse(server.LastPromptBodyJson!);
        var firstPromptMessageId = firstPrompt.RootElement.GetProperty("messageID").GetString();
        Assert.False(string.IsNullOrWhiteSpace(firstPromptMessageId));
        server.SetMessages(existingSessionId,
        [
            server.CreateUserMessage("msg-restored-user", "restore this conversation"),
            server.CreateAssistantMessage("msg-restored-final", "Restored answer", "msg-restored-user", "stop"),
            server.CreateUserMessage(firstPromptMessageId!, "first post-restart prompt"),
            server.CreateAssistantMessage("msg-first-tool", "checking", firstPromptMessageId, "tool-calls"),
            server.CreateAssistantMessage("msg-first-final", "first done", firstPromptMessageId, "stop"),
        ]);
        server.SetTurnsPayload(existingSessionId, new
        {
            turns = new[]
            {
                CreateTurnPayload("msg-restored-user", Array.Empty<string>(), "msg-restored-final"),
                CreateTurnPayload(firstPromptMessageId!, ["msg-first-tool"], "msg-first-final"),
            },
        });
        server.SetStatus(existingSessionId, new { type = "idle" });
        PushUserMessageEvents(server, existingSessionId, firstPromptMessageId!, "first post-restart prompt");
        await WaitUntilAfterPushingMessageUpdateAsync(
            server,
            session,
            () => session.WorkBoundaries.Count == 2
                && session.WorkBoundaries.Any(boundary => boundary.StartMessageId == firstPromptMessageId && boundary.FinalOutputMessageId == "msg-first-final"),
            TimeSpan.FromSeconds(10));
        Assert.True(server.CountRequests($"/session/{existingSessionId}/transcript_window") > windowRequestsAfterRestore);

        var windowRequestsAfterFirstRepair = server.CountRequests($"/session/{existingSessionId}/transcript_window");
        await session.SubmitAsync("second post-restart prompt");
        Assert.NotNull(server.LastPromptBodyJson);
        using var secondPrompt = JsonDocument.Parse(server.LastPromptBodyJson!);
        var secondPromptMessageId = secondPrompt.RootElement.GetProperty("messageID").GetString();
        Assert.False(string.IsNullOrWhiteSpace(secondPromptMessageId));
        server.SetMessages(existingSessionId,
        [
            server.CreateUserMessage("msg-restored-user", "restore this conversation"),
            server.CreateAssistantMessage("msg-restored-final", "Restored answer", "msg-restored-user", "stop"),
            server.CreateUserMessage(firstPromptMessageId!, "first post-restart prompt"),
            server.CreateAssistantMessage("msg-first-tool", "checking", firstPromptMessageId, "tool-calls"),
            server.CreateAssistantMessage("msg-first-final", "first done", firstPromptMessageId, "stop"),
            server.CreateUserMessage(secondPromptMessageId!, "second post-restart prompt"),
            server.CreateAssistantMessage("msg-second-tool", "checking again", secondPromptMessageId, "tool-calls"),
            server.CreateAssistantMessage("msg-second-final", "second done", secondPromptMessageId, "stop"),
        ]);
        server.SetTurnsPayload(existingSessionId, new
        {
            turns = new[]
            {
                CreateTurnPayload("msg-restored-user", Array.Empty<string>(), "msg-restored-final"),
                CreateTurnPayload(firstPromptMessageId!, ["msg-first-tool"], "msg-first-final"),
                CreateTurnPayload(secondPromptMessageId!, ["msg-second-tool"], "msg-second-final"),
            },
        });
        server.SetStatus(existingSessionId, new { type = "idle" });
        PushUserMessageEvents(server, existingSessionId, secondPromptMessageId!, "second post-restart prompt");
        await WaitUntilAfterPushingMessageUpdateAsync(
            server,
            session,
            () => session.WorkBoundaries.Count == 3
                && session.WorkBoundaries.Any(boundary => boundary.StartMessageId == secondPromptMessageId && boundary.FinalOutputMessageId == "msg-second-final"),
            TimeSpan.FromSeconds(10));
        Assert.True(server.CountRequests($"/session/{existingSessionId}/transcript_window") > windowRequestsAfterFirstRepair);

        static object CreateTurnPayload(string startMessageId, IReadOnlyList<string> intermediateMessageIds, string finalOutputMessageId)
        {
            return new
            {
                id = $"turn:{startMessageId}",
                startMessageID = startMessageId,
                intermediateMessageIDs = intermediateMessageIds,
                compactionBoundaryMessageIDs = Array.Empty<string>(),
                finalOutputMessageID = finalOutputMessageId,
                status = "complete",
            };
        }
    }

    [Fact]
    public async Task RuntimeBuildsCompactionSummaryWorkBoundaryFromDeterministicMetadata()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();

        await session.SubmitAsync("inspect compacted work");

        Assert.NotNull(server.LastPromptBodyJson);
        using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
        var promptMessageId = prompt.RootElement.GetProperty("messageID").GetString();
        Assert.False(string.IsNullOrWhiteSpace(promptMessageId));

        server.SetMessages(session.SessionId,
        [
            server.CreateUserMessage(promptMessageId!, "inspect compacted work"),
            server.CreateAssistantMessage("msg-pre", "calling tool", promptMessageId, "tool-calls"),
            server.CreateCompactionMessage("msg-compact", markerId: "marker-1", tailStartId: "tail-1"),
            server.CreateSummaryMessage("msg-summary", "summary preview with full details", "msg-compact"),
            server.CreateSyntheticContinueMessage("msg-continue"),
            server.CreateAssistantMessage("msg-post", "checking result", "msg-continue", "tool-calls"),
            server.CreateAssistantMessage("msg-final", "done after compaction", "msg-continue", "stop"),
        ]);
        server.SetTurnsPayload(session.SessionId, new
        {
            turns = new[]
            {
                new
                {
                    id = $"turn:{promptMessageId}",
                    startMessageID = promptMessageId,
                    intermediateMessageIDs = new[] { "msg-pre", "msg-post" },
                    compactionBoundaryMessageIDs = new[] { "msg-compact" },
                    finalOutputMessageID = "msg-final",
                    status = "complete",
                    compaction = new
                    {
                        compactionMessageID = "msg-compact",
                        summaryMessageID = "msg-summary",
                        summaryPreview = "summary preview with full details",
                        fullSummary = "summary preview with full details",
                        preCompactionMessageIDs = new[] { "msg-pre" },
                        postCompactionMessageIDs = new[] { "msg-post" },
                        syntheticPromptMessageIDs = new[] { "msg-continue" },
                        replayPromptMessageIDs = Array.Empty<string>(),
                        recallMarkerID = "marker-1",
                        recallTailStartMessageID = "tail-1",
                    },
                },
            },
        });
        server.SetStatus(session.SessionId, new { type = "idle" });
        server.PushEvent("message.updated", new { sessionID = session.SessionId });
        server.PushEvent("session.idle", new { sessionID = session.SessionId });

        await WaitUntilAfterPushingMessageUpdateAsync(
            server,
            session,
            () => session.WorkBoundaries.Count == 1
                && session.WorkBoundaries[0].IsComplete
                && session.WorkBoundaries[0].CompactionCollapse is not null,
            TimeSpan.FromSeconds(10));

        var boundary = Assert.Single(session.WorkBoundaries);
        Assert.True(boundary.IsComplete);
        Assert.Equal("msg-final", boundary.FinalOutputMessageId);
        Assert.NotNull(boundary.CompactionCollapse);
        var compaction = boundary.CompactionCollapse!;
        Assert.Equal("msg-compact", compaction.CompactionMessageId);
        Assert.Equal("msg-summary", compaction.SummaryMessageId);
        Assert.Equal("summary preview with full details", compaction.SummaryPreview);
        Assert.Equal(["msg-pre"], compaction.PreCompactionMessageIds);
        Assert.Equal(["msg-post"], compaction.PostCompactionMessageIds);
        Assert.Equal(["msg-continue"], compaction.SyntheticPromptMessageIds);
        Assert.Equal("marker-1", compaction.RecallMarkerId);
        Assert.True(session.Messages.Single(message => message.Id == "msg-summary").Metadata.IsSummaryMessage);
        Assert.True(session.Messages.Single(message => message.Id == "msg-continue").Parts.OfType<OpenCodeTextMessagePart>().Single().IsCompactionContinue);
    }

    [Fact]
    public async Task TranscriptReconciledEventAcceptsCompleteWindowThatOmitsArchivedPendingMarker()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        server.PushEvent("message.updated", new
        {
            sessionID = session.SessionId,
            info = new
            {
                id = "msg-compact",
                role = "user",
                time = new { created },
            },
        });
        await WaitUntilAsync(
            () => session.Messages.Any(message => message.Id == "msg-compact"),
            TimeSpan.FromSeconds(3));

        var summary = server.CreateSummaryMessage("msg-summary", "summary", "msg-compact");
        var archived = new[] { server.CreateUserMessage("msg-source", "source") };
        var descriptor = server.CreateArchiveDescriptor(
            "archive-1",
            "archive-revision-1",
            "msg-compact",
            "msg-summary",
            "msg-source",
            archived);
        server.SetMessages(session.SessionId, [summary]);
        server.SetTranscriptWindowDescriptors(descriptor);
        var path = $"/session/{session.SessionId}/transcript_window";
        var before = server.CountRequests(path);
        var completedRefreshesBefore = session.ExportDiagnosticSnapshot().Refreshes.Count(entry => entry.Phase == "complete");

        server.PushEvent("session.transcript.reconciled", new { sessionID = session.SessionId });

        await WaitUntilAsync(() => server.CountRequests(path) > before, TimeSpan.FromSeconds(3));
        await WaitUntilAsync(
            () => session.ExportDiagnosticSnapshot().Refreshes.Count(entry => entry.Phase == "complete") > completedRefreshesBefore,
            TimeSpan.FromSeconds(3));
        Assert.Equal(OpenCodeTranscriptWindowStatus.Complete, session.TranscriptWindow.Status);
        Assert.DoesNotContain(session.Messages, message => message.Id == "msg-compact");
        Assert.Contains(session.Messages, message => message.Id == "msg-summary");
        Assert.Equal(descriptor, Assert.Single(session.TranscriptWindow.ArchiveDescriptors));
        Assert.Contains(session.ExportDiagnosticSnapshot().Events, entry =>
            entry.EventType == "session.transcript.reconciled"
            && entry.Action == "received");
    }

    [Fact]
    public async Task TranscriptReconciledEventAcceptsCompleteCompactedWindowDespiteOlderLiveCatchUpHeuristic()
    {
        using var server = new FakeOpenCodeServer();
        object[] preCompactionMessages =
        [
            server.CreateUserMessage("msg-user-1", "first prompt"),
            server.CreateAssistantMessage("msg-assistant-1", "first answer", "msg-user-1", "stop"),
            server.CreateUserMessage("msg-user-2", "second prompt"),
            server.CreateAssistantMessage("msg-assistant-2", "second answer", "msg-user-2", "stop"),
            server.CreateUserMessage("msg-user-3", "third prompt"),
            server.CreateReasoningMessage("msg-tail", "longer live reasoning", "msg-user-3"),
        ];
        server.SetMessages(server.SessionId, preCompactionMessages);
        await using var session = await server.CreateSessionAsync();
        await WaitUntilAsync(() => session.Messages.Count == preCompactionMessages.Length, TimeSpan.FromSeconds(3));

        var descriptor = server.CreateArchiveDescriptor(
            "archive-1",
            "archive-revision-1",
            "marker-1",
            "msg-tail",
            "msg-user-1",
            preCompactionMessages[..^1]);
        server.SetMessages(session.SessionId, [server.CreateReasoningMessage("msg-tail", "short", "msg-user-3")]);
        server.SetTranscriptWindowDescriptors(descriptor);
        var path = $"/session/{session.SessionId}/transcript_window";
        var before = server.CountRequests(path);

        server.PushEvent("session.transcript.reconciled", new { sessionID = session.SessionId });

        await WaitUntilAsync(() => server.CountRequests(path) > before, TimeSpan.FromSeconds(3));
        await WaitUntilAsync(
            () => session.TranscriptWindow.Status == OpenCodeTranscriptWindowStatus.Complete,
            TimeSpan.FromSeconds(3));
        var tail = Assert.Single(session.Messages);
        Assert.Equal("msg-tail", tail.Id);
        Assert.Equal("short", Assert.Single(tail.Parts.OfType<OpenCodeReasoningMessagePart>()).Text);
        Assert.Equal(descriptor, Assert.Single(session.TranscriptWindow.ArchiveDescriptors));
    }

    [Fact]
    public async Task CompleteCompactedWindowPreservesRuntimeTerminalPromptPairAsStaleLiveState()
    {
        using var server = new FakeOpenCodeServer();
        var prompt = server.CreateUserMessage("msg-unfinished", "unfinished prompt");
        server.SetMessages(server.SessionId, [prompt]);
        server.SetStatus(server.SessionId, new { type = "idle" });
        await using var session = await server.CreateSessionAsync(existingSessionId: server.SessionId);
        await WaitUntilAsync(
            () => session.Messages.Any(message => IsRuntimeTerminalPromptMessage(
                message,
                "opencodeavalonia_runtime_prompt_interrupted",
                "msg-unfinished")),
            TimeSpan.FromSeconds(3));

        var descriptor = server.CreateArchiveDescriptor(
            "archive-1",
            "archive-revision-1",
            "marker-1",
            null,
            "msg-unfinished",
            [prompt]);
        server.SetMessages(session.SessionId, Array.Empty<object>());
        server.SetTranscriptWindowDescriptors(descriptor);
        var path = $"/session/{session.SessionId}/transcript_window";
        var before = server.CountRequests(path);

        server.PushEvent("session.transcript.reconciled", new { sessionID = session.SessionId });

        await WaitUntilAsync(() => server.CountRequests(path) > before, TimeSpan.FromSeconds(3));
        await WaitUntilAsync(
            () => session.TranscriptWindow.Status == OpenCodeTranscriptWindowStatus.Stale,
            TimeSpan.FromSeconds(3));
        Assert.Contains(session.Messages, message => message.Id == "msg-unfinished");
        Assert.Contains(session.Messages, message => IsRuntimeTerminalPromptMessage(
            message,
            "opencodeavalonia_runtime_prompt_interrupted",
            "msg-unfinished"));
        Assert.Equal(descriptor, Assert.Single(session.TranscriptWindow.ArchiveDescriptors));
    }

    [Fact]
    public async Task RuntimeBuildsProvisionalCompactionBoundaryFromLiveCompactionFacts()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();

        server.SetMessages(session.SessionId,
        [
            server.CreateUserMessage("msg-prior-user", "earlier prompt"),
            server.CreateAssistantMessage("msg-prior-final", "earlier answer", "msg-prior-user", "stop"),
            server.CreateUserMessage("msg-start", "start work"),
            server.CreateAssistantMessage("msg-pre", "calling tool", "msg-start", "tool-calls"),
            server.CreateCompactionMessage("msg-compact", markerId: "marker-1", tailStartId: "tail-1", overflow: true),
            server.CreateSummaryMessage("msg-summary", string.Empty, "msg-compact", finishReason: null),
        ]);
        server.SetStatus(session.SessionId, new { type = "busy" });
        server.PushEvent("message.updated", new { sessionID = session.SessionId });
        await WaitUntilAsync(
            () => session.Messages.Any(message => message.Id == "msg-summary")
                && session.WorkBoundaries.Any(boundary => boundary.CompactionCollapse is not null),
            TimeSpan.FromSeconds(3));

        server.PushEvent("session.compacted", new { sessionID = session.SessionId });

        await WaitUntilAsync(
            () => session.Messages.Any(message => message.Id == "msg-summary")
                && session.WorkBoundaries.Any(boundary => boundary.CompactionCollapse is not null),
            TimeSpan.FromSeconds(3));

        var pendingBoundary = Assert.Single(session.WorkBoundaries, boundary => boundary.CompactionCollapse is not null);
        Assert.False(pendingBoundary.IsComplete);
        Assert.Equal("msg-start", pendingBoundary.StartMessageId);
        Assert.Equal(["msg-pre"], pendingBoundary.IntermediateMessageIds);
        Assert.Equal(["msg-compact"], pendingBoundary.CompactionBoundaryMessageIds);
        Assert.Null(pendingBoundary.FinalOutputMessageId);
        Assert.True(session.Capabilities.SupportsAuthoritativeWorkBoundaries);
        var pendingCompaction = pendingBoundary.CompactionCollapse!;
        Assert.Equal("msg-compact", pendingCompaction.CompactionMessageId);
        Assert.Equal("msg-summary", pendingCompaction.SummaryMessageId);
        Assert.Equal("Compacted", pendingCompaction.SummaryPreview);
        Assert.Equal("Compacted", pendingCompaction.SummaryPreview);
        Assert.Equal(["msg-pre"], pendingCompaction.PreCompactionMessageIds);

        server.PushEvent("message.part.delta", new
        {
            sessionID = session.SessionId,
            messageID = "msg-summary",
            partID = "0",
            field = "text",
            delta = "---\n## Goal\nRespond to a simple API test interaction.",
        });

        await WaitUntilAsync(
            () => session.WorkBoundaries.Any(boundary => string.Equals(
                    boundary.CompactionCollapse?.SummaryPreview,
                    "--- ## Goal Respond to a simple API test interaction.",
                    StringComparison.Ordinal)),
            TimeSpan.FromSeconds(3));

        var boundary = Assert.Single(session.WorkBoundaries, candidate => candidate.CompactionCollapse is not null);
        Assert.False(boundary.IsComplete);
        Assert.Equal("msg-start", boundary.StartMessageId);
        Assert.Equal(["msg-pre"], boundary.IntermediateMessageIds);
        Assert.Equal(["msg-compact"], boundary.CompactionBoundaryMessageIds);
        Assert.Null(boundary.FinalOutputMessageId);
        Assert.True(session.Capabilities.SupportsAuthoritativeWorkBoundaries);
        var compaction = boundary.CompactionCollapse!;
        Assert.Equal("msg-compact", compaction.CompactionMessageId);
        Assert.Equal("msg-summary", compaction.SummaryMessageId);
        Assert.Equal(["msg-pre"], compaction.PreCompactionMessageIds);
        Assert.Equal("--- ## Goal Respond to a simple API test interaction.", compaction.SummaryPreview);
        Assert.Equal("marker-1", compaction.RecallMarkerId);
        Assert.Equal("tail-1", compaction.RecallTailStartMessageId);
    }

    [Fact]
    public async Task RuntimeOverlaysLiveCompactionSummaryTextWithoutDowngradingAuthoritativeBoundary()
    {
        using var server = new FakeOpenCodeServer();

        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-start", "start work"),
            server.CreateAssistantMessage("msg-pre", "calling tool", "msg-start", "tool-calls"),
            server.CreateCompactionMessage("msg-compact", markerId: "marker-1", tailStartId: "tail-1", overflow: true),
            server.CreateSummaryMessage("msg-summary", "first", "msg-compact"),
            server.CreateReplayMessage("msg-replay", "start work", "msg-start"),
            server.CreateAssistantMessage("msg-post", "checking replay", "msg-replay", "tool-calls"),
            server.CreateAssistantMessage("msg-final", "final answer", "msg-replay", "stop"),
        ]);
        server.SetTurnsPayload(server.SessionId, new
        {
            turns = new[]
            {
                new
                {
                    id = "turn:msg-start",
                    startMessageID = "msg-start",
                    intermediateMessageIDs = new[] { "msg-pre", "msg-post" },
                    compactionBoundaryMessageIDs = new[] { "msg-compact" },
                    finalOutputMessageID = "msg-final",
                    status = "complete",
                    compaction = new
                    {
                        compactionMessageID = "msg-compact",
                        summaryMessageID = "msg-summary",
                        summaryPreview = "first",
                        fullSummary = "first",
                        preCompactionMessageIDs = new[] { "msg-pre" },
                        postCompactionMessageIDs = new[] { "msg-post" },
                        syntheticPromptMessageIDs = Array.Empty<string>(),
                        replayPromptMessageIDs = new[] { "msg-replay" },
                        recallMarkerID = "marker-1",
                        recallTailStartMessageID = "tail-1",
                    },
                },
            },
        });
        server.SetStatus(server.SessionId, new { type = "busy" });
        await using var session = await server.CreateSessionAsync();

        await WaitUntilAsync(
            () => session.WorkBoundaries.Count == 1
                && session.WorkBoundaries[0].IsComplete
                && session.WorkBoundaries[0].CompactionCollapse?.SummaryPreview == "first",
            TimeSpan.FromSeconds(10));

        server.PushEvent("message.part.delta", new
        {
            sessionID = session.SessionId,
            messageID = "msg-summary",
            partID = "0",
            field = "text",
            delta = " second",
        });

        await WaitUntilAsync(
            () => session.WorkBoundaries.Count == 1 && session.WorkBoundaries[0].CompactionCollapse?.SummaryPreview == "first second",
            TimeSpan.FromSeconds(3));

        var boundary = Assert.Single(session.WorkBoundaries);
        Assert.True(boundary.IsComplete);
        Assert.Equal("msg-final", boundary.FinalOutputMessageId);
        Assert.Equal(["msg-pre", "msg-post"], boundary.IntermediateMessageIds);
        Assert.Equal(["msg-replay"], boundary.CompactionCollapse!.ReplayPromptMessageIds);
        Assert.Equal(["msg-post"], boundary.CompactionCollapse.PostCompactionMessageIds);
        Assert.Equal("first second", boundary.CompactionCollapse.SummaryPreview);
    }

    [Fact]
    public async Task RuntimeMergesSecondLiveCompactionWithPriorBoundaryWhenTurnsAreFirstOnly()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-start-1", "first prompt"),
            server.CreateAssistantMessage("msg-pre-1", "first tool", "msg-start-1", "tool-calls"),
            server.CreateCompactionMessage("msg-compact-1", markerId: "marker-1", tailStartId: "tail-1", overflow: true),
            server.CreateSummaryMessage("msg-summary-1", "first summary", "msg-compact-1"),
            server.CreateReplayMessage("msg-replay-1", "first prompt", "msg-start-1"),
            server.CreateAssistantMessage("msg-final-1", "first final", "msg-replay-1", "stop"),
            server.CreateUserMessage("msg-start-2", "second prompt"),
            server.CreateAssistantMessage("msg-pre-2", "second tool", "msg-start-2", "tool-calls"),
            server.CreateCompactionMessage("msg-compact-2", markerId: "marker-2", tailStartId: "tail-2", overflow: true),
            server.CreateSummaryMessage("msg-summary-2", "second summary streaming", "msg-compact-2", finishReason: null),
        ]);
        server.SetTurnsPayload(server.SessionId, new
        {
            turns = new[]
            {
                new
                {
                    id = "turn:msg-start-1",
                    startMessageID = "msg-start-1",
                    intermediateMessageIDs = new[] { "msg-pre-1" },
                    compactionBoundaryMessageIDs = new[] { "msg-compact-1" },
                    finalOutputMessageID = "msg-final-1",
                    status = "complete",
                    compaction = new
                    {
                        compactionMessageID = "msg-compact-1",
                        summaryMessageID = "msg-summary-1",
                        summaryPreview = "first summary",
                        fullSummary = "first summary",
                        preCompactionMessageIDs = new[] { "msg-pre-1" },
                        postCompactionMessageIDs = Array.Empty<string>(),
                        syntheticPromptMessageIDs = Array.Empty<string>(),
                        replayPromptMessageIDs = new[] { "msg-replay-1" },
                        recallMarkerID = "marker-1",
                        recallTailStartMessageID = "tail-1",
                    },
                },
            },
        });
        server.SetStatus(server.SessionId, new { type = "busy" });

        await using var session = await server.CreateSessionAsync();
        var transcriptChangeCount = 0;
        session.Changed += (_, args) =>
        {
            if (args.HasChange(OpenCodeSessionChangeKind.Transcript))
            {
                Interlocked.Increment(ref transcriptChangeCount);
            }
        };

        await WaitUntilAsync(
            () => session.WorkBoundaries.Count == 2
                && session.WorkBoundaries.Any(boundary => boundary.CompactionCollapse?.CompactionMessageId == "msg-compact-1" && boundary.IsComplete)
                && session.WorkBoundaries.Any(boundary => boundary.CompactionCollapse?.CompactionMessageId == "msg-compact-2" && !boundary.IsComplete),
            TimeSpan.FromSeconds(3));

        var changesBeforeStaleTurnsRefresh = Volatile.Read(ref transcriptChangeCount);
        server.PushEvent("session.updated", new
        {
            sessionID = session.SessionId,
        });
        await WaitUntilAsync(
            () => Volatile.Read(ref transcriptChangeCount) > changesBeforeStaleTurnsRefresh,
            TimeSpan.FromSeconds(3));

        Assert.True(session.Capabilities.SupportsAuthoritativeWorkBoundaries);
        Assert.Equal(["msg-compact-1", "msg-compact-2"], session.WorkBoundaries.Select(boundary => boundary.CompactionCollapse!.CompactionMessageId).ToArray());
    }

    [Fact]
    public async Task RuntimeFailsClosedAndPreservesPriorCompactionWhenTurnFactsAreMalformed()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-start-1", "first prompt"),
            server.CreateAssistantMessage("msg-pre-1", "first tool", "msg-start-1", "tool-calls"),
            server.CreateCompactionMessage("msg-compact-1", markerId: "marker-1", tailStartId: "tail-1", overflow: true),
            server.CreateSummaryMessage("msg-summary-1", "first summary", "msg-compact-1"),
            server.CreateReplayMessage("msg-replay-1", "first prompt", "msg-start-1"),
            server.CreateAssistantMessage("msg-final-1", "first final", "msg-replay-1", "stop"),
        ]);
        server.SetTurnsPayload(server.SessionId, new
        {
            turns = new[]
            {
                new
                {
                    id = "turn:msg-start-1",
                    startMessageID = "msg-start-1",
                    intermediateMessageIDs = new[] { "msg-pre-1" },
                    compactionBoundaryMessageIDs = new[] { "msg-compact-1" },
                    finalOutputMessageID = "msg-final-1",
                    status = "complete",
                    compaction = new
                    {
                        compactionMessageID = "msg-compact-1",
                        summaryMessageID = "msg-summary-1",
                        summaryPreview = "first summary",
                        fullSummary = "first summary",
                        preCompactionMessageIDs = new[] { "msg-pre-1" },
                        postCompactionMessageIDs = Array.Empty<string>(),
                        syntheticPromptMessageIDs = Array.Empty<string>(),
                        replayPromptMessageIDs = new[] { "msg-replay-1" },
                        recallMarkerID = "marker-1",
                        recallTailStartMessageID = "tail-1",
                    },
                },
            },
        });

        await using var session = await server.CreateSessionAsync();
        Assert.Single(session.WorkBoundaries);

        server.SetMessages(session.SessionId,
        [
            server.CreateUserMessage("msg-start-1", "first prompt"),
            server.CreateAssistantMessage("msg-pre-1", "first tool", "msg-start-1", "tool-calls"),
            server.CreateCompactionMessage("msg-compact-1", markerId: "marker-1", tailStartId: "tail-1", overflow: true),
            server.CreateSummaryMessage("msg-summary-1", "first summary", "msg-compact-1"),
            server.CreateReplayMessage("msg-replay-1", "first prompt", "msg-start-1"),
            server.CreateAssistantMessage("msg-final-1", "first final", "msg-replay-1", "stop"),
            server.CreateUserMessage("msg-start-2", "second prompt"),
            server.CreateAssistantMessage("msg-pre-2", "second tool", "msg-start-2", "tool-calls"),
            server.CreateCompactionMessage("msg-compact-2", markerId: "marker-2", tailStartId: "tail-2", overflow: true),
            server.CreateSummaryMessage("msg-summary-2", "second summary streaming", "msg-compact-2", finishReason: null),
        ]);
        server.SetTurnsPayload(session.SessionId, new { turns = new object[] { "not-a-turn-object" } });
        server.SetStatus(session.SessionId, new { type = "busy" });
        server.PushEvent("message.updated", new { sessionID = session.SessionId });

        await WaitUntilAsync(
            () => session.State == OpenCodeSessionState.Faulted
                && session.LastError?.Contains("turn must be an object", StringComparison.Ordinal) == true,
            TimeSpan.FromSeconds(3));

        var boundary = Assert.Single(session.WorkBoundaries);
        Assert.True(boundary.IsComplete);
        Assert.Equal("msg-compact-1", boundary.CompactionCollapse?.CompactionMessageId);
    }

    [Fact]
    public async Task RuntimeBuildsOverflowCompactionBoundaryFromReplayMetadata()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();

        await session.SubmitAsync("inspect overflow compaction");

        Assert.NotNull(server.LastPromptBodyJson);
        using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
        var promptMessageId = prompt.RootElement.GetProperty("messageID").GetString();
        Assert.False(string.IsNullOrWhiteSpace(promptMessageId));

        server.SetMessages(session.SessionId,
        [
            server.CreateUserMessage(promptMessageId!, "inspect overflow compaction"),
            server.CreateAssistantMessage("msg-pre", "calling tool", promptMessageId, "tool-calls"),
            server.CreateCompactionMessage("msg-compact", markerId: "marker-1", tailStartId: "tail-1", overflow: true),
            server.CreateSummaryMessage("msg-summary", "overflow summary with full details", "msg-compact"),
            server.CreateReplayMessage("msg-replay", "replayed prompt", promptMessageId!),
            server.CreateAssistantMessage("msg-post", "checking replay result", "msg-replay", "tool-calls"),
            server.CreateAssistantMessage("msg-final", "done after overflow compaction", "msg-replay", "stop"),
        ]);
        server.SetTurnsPayload(session.SessionId, new
        {
            turns = new[]
            {
                new
                {
                    id = $"turn:{promptMessageId}",
                    startMessageID = promptMessageId,
                    intermediateMessageIDs = new[] { "msg-pre", "msg-post" },
                    compactionBoundaryMessageIDs = new[] { "msg-compact" },
                    finalOutputMessageID = "msg-final",
                    status = "complete",
                    compaction = new
                    {
                        compactionMessageID = "msg-compact",
                        summaryMessageID = "msg-summary",
                        summaryPreview = "overflow summary with full details",
                        fullSummary = "overflow summary with full details",
                        preCompactionMessageIDs = new[] { "msg-pre" },
                        postCompactionMessageIDs = new[] { "msg-post" },
                        syntheticPromptMessageIDs = Array.Empty<string>(),
                        replayPromptMessageIDs = new[] { "msg-replay" },
                        recallMarkerID = "marker-1",
                        recallTailStartMessageID = "tail-1",
                    },
                },
            },
        });
        server.SetStatus(session.SessionId, new { type = "idle" });
        server.PushEvent("message.updated", new { sessionID = session.SessionId });
        server.PushEvent("session.idle", new { sessionID = session.SessionId });

        await WaitUntilAfterPushingMessageUpdateAsync(
            server,
            session,
            () => session.WorkBoundaries.Count == 1
                && session.WorkBoundaries[0].IsComplete
                && session.WorkBoundaries[0].CompactionCollapse is not null,
            TimeSpan.FromSeconds(10));

        var boundary = Assert.Single(session.WorkBoundaries);
        Assert.NotNull(boundary.CompactionCollapse);
        var compaction = boundary.CompactionCollapse!;
        Assert.True(boundary.IsComplete);
        Assert.Equal("msg-final", boundary.FinalOutputMessageId);
        Assert.Equal(["msg-replay"], compaction.ReplayPromptMessageIds);
        Assert.Empty(compaction.SyntheticPromptMessageIds);
        Assert.True(session.Messages.Single(message => message.Id == "msg-compact").Parts.OfType<OpenCodeCompactionMessagePart>().Single().IsOverflow);
        Assert.True(session.Messages.Single(message => message.Id == "msg-replay").Parts.OfType<OpenCodeTextMessagePart>().Single().IsCompactionReplay);
    }

    [Fact]
    public async Task RuntimeWorkBoundaryDoesNotCaptureAssistantOutputAfterNextSubmittedPrompt()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();

        await session.SubmitAsync("first prompt");
        Assert.NotNull(server.LastPromptBodyJson);
        using var firstPrompt = JsonDocument.Parse(server.LastPromptBodyJson!);
        var firstPromptMessageId = firstPrompt.RootElement.GetProperty("messageID").GetString();
        Assert.False(string.IsNullOrWhiteSpace(firstPromptMessageId));

        server.SetMessages(session.SessionId,
        [
            server.CreateUserMessage(firstPromptMessageId!, "first prompt"),
            server.CreateAssistantMessage("msg-first-answer", "first answer", firstPromptMessageId, "stop"),
        ]);
        server.SetTurnsPayload(session.SessionId, new
        {
            turns = new[]
            {
                new
                {
                    id = $"turn:{firstPromptMessageId}",
                    startMessageID = firstPromptMessageId,
                    intermediateMessageIDs = Array.Empty<string>(),
                    compactionBoundaryMessageIDs = Array.Empty<string>(),
                    finalOutputMessageID = (string?)"msg-first-answer",
                    status = "complete",
                },
            },
        });
        server.SetStatus(session.SessionId, new { type = "idle" });
        server.PushEvent("message.updated", new { sessionID = session.SessionId });
        server.PushEvent("session.idle", new { sessionID = session.SessionId });

        await WaitUntilAfterPushingMessageUpdateAsync(
            server,
            session,
            () => session.State == OpenCodeSessionState.Ready
                  && session.WorkBoundaries.Count == 1
                  && session.WorkBoundaries[0].IsComplete,
            TimeSpan.FromSeconds(10));

        await session.SubmitAsync("second prompt");
        Assert.NotNull(server.LastPromptBodyJson);
        using var secondPrompt = JsonDocument.Parse(server.LastPromptBodyJson!);
        var secondPromptMessageId = secondPrompt.RootElement.GetProperty("messageID").GetString();
        Assert.False(string.IsNullOrWhiteSpace(secondPromptMessageId));

        server.SetMessages(session.SessionId,
        [
            server.CreateUserMessage(firstPromptMessageId!, "first prompt"),
            server.CreateAssistantMessage("msg-first-answer", "first answer", firstPromptMessageId, "stop"),
            server.CreateUserMessage(secondPromptMessageId!, "second prompt"),
            server.CreateAssistantMessage("msg-second-answer", "second answer", firstPromptMessageId, "stop"),
        ]);
        server.SetTurnsPayload(session.SessionId, new
        {
            turns = new[]
            {
                new
                {
                    id = $"turn:{firstPromptMessageId}",
                    startMessageID = firstPromptMessageId,
                    intermediateMessageIDs = Array.Empty<string>(),
                    compactionBoundaryMessageIDs = Array.Empty<string>(),
                    finalOutputMessageID = (string?)"msg-first-answer",
                    status = "complete",
                },
                new
                {
                    id = $"turn:{secondPromptMessageId}",
                    startMessageID = secondPromptMessageId,
                    intermediateMessageIDs = Array.Empty<string>(),
                    compactionBoundaryMessageIDs = Array.Empty<string>(),
                    finalOutputMessageID = (string?)null,
                    status = "incomplete",
                },
            },
        });
        server.SetStatus(session.SessionId, new { type = "idle" });
        server.PushEvent("message.updated", new { sessionID = session.SessionId });
        server.PushEvent("session.idle", new { sessionID = session.SessionId });

        await WaitUntilAfterPushingMessageUpdateAsync(
            server,
            session,
            () => session.State == OpenCodeSessionState.Ready && session.WorkBoundaries.Count == 1,
            TimeSpan.FromSeconds(10));

        var firstBoundary = Assert.Single(session.WorkBoundaries, boundary => boundary.StartMessageId == firstPromptMessageId);
        Assert.Equal("msg-first-answer", firstBoundary.FinalOutputMessageId);
        Assert.DoesNotContain("msg-second-answer", firstBoundary.IntermediateMessageIds);
        Assert.DoesNotContain(session.WorkBoundaries, boundary => boundary.StartMessageId == secondPromptMessageId);
        Assert.Contains(session.Messages, message => message.Id == "msg-second-answer");
    }

    [Fact]
    public async Task SubmittedPromptInvalidCurrentTurnDoesNotDropPriorCompletedBoundaries()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-prior-user", "prior prompt"),
            server.CreateAssistantMessage("msg-prior-tool", "prior work", "msg-prior-user", "tool-calls"),
            server.CreateAssistantMessage("msg-prior-final", "prior final", "msg-prior-user", "stop"),
        ]);
        server.SetTurnsPayload(server.SessionId, new
        {
            turns = new[]
            {
                new
                {
                    id = "turn:msg-prior-user",
                    startMessageID = "msg-prior-user",
                    intermediateMessageIDs = new[] { "msg-prior-tool" },
                    compactionBoundaryMessageIDs = Array.Empty<string>(),
                    finalOutputMessageID = "msg-prior-final",
                    status = "complete",
                },
            },
        });
        await using var session = await server.CreateSessionAsync();
        Assert.Single(session.WorkBoundaries);
        var gate = server.DelayNextPromptAsyncRequest();
        var submitTask = session.SubmitAsync("next prompt");

        try
        {
            await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.NotNull(server.LastPromptBodyJson);
            using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
            var nextPromptMessageId = prompt.RootElement.GetProperty("messageID").GetString();
            Assert.False(string.IsNullOrWhiteSpace(nextPromptMessageId));

            server.SetMessages(session.SessionId,
            [
                server.CreateUserMessage("msg-prior-user", "prior prompt"),
                server.CreateAssistantMessage("msg-prior-tool", "prior work", "msg-prior-user", "tool-calls"),
                server.CreateAssistantMessage("msg-prior-final", "prior final", "msg-prior-user", "stop"),
                server.CreateUserMessage(nextPromptMessageId!, "next prompt"),
            ]);
            server.SetTurnsPayload(session.SessionId, new
            {
                turns = new[]
                {
                    new
                    {
                        id = "turn:msg-prior-user",
                        startMessageID = "msg-prior-user",
                        intermediateMessageIDs = new[] { "msg-prior-tool" },
                        compactionBoundaryMessageIDs = Array.Empty<string>(),
                        finalOutputMessageID = (string?)"msg-prior-final",
                        status = "complete",
                    },
                    new
                    {
                        id = $"turn:{nextPromptMessageId}",
                        startMessageID = nextPromptMessageId,
                        intermediateMessageIDs = new[] { "msg-current-missing" },
                        compactionBoundaryMessageIDs = Array.Empty<string>(),
                        finalOutputMessageID = (string?)null,
                        status = "incomplete",
                    },
                },
            });
            server.SetStatus(session.SessionId, new { type = "busy" });
            gate.Release();
            await submitTask;
            server.PushEvent("session.updated", new { sessionID = session.SessionId });

            await WaitUntilAsync(
                () => session.ExportDiagnosticSnapshot().Events.Any(entry => entry.Kind == "transcript-window" && entry.Action == "facts-invalid"),
                TimeSpan.FromSeconds(3));

            var boundary = Assert.Single(session.WorkBoundaries);
            Assert.Equal("msg-prior-user", boundary.StartMessageId);
            Assert.Equal(["msg-prior-tool"], boundary.IntermediateMessageIds);
            Assert.Equal("msg-prior-final", boundary.FinalOutputMessageId);
            Assert.DoesNotContain(session.WorkBoundaries, item => string.Equals(item.StartMessageId, nextPromptMessageId, StringComparison.Ordinal));
            Assert.True(session.Capabilities.SupportsAuthoritativeWorkBoundaries);
        }
        finally
        {
            gate.Release();
        }
    }

    [Fact]
    public async Task SubmittedPromptDoesNotCarryForwardBoundaryWhenPriorMessageIsDeleted()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-prior-user", "prior prompt"),
            server.CreateAssistantMessage("msg-prior-tool", "prior work", "msg-prior-user", "tool-calls"),
            server.CreateAssistantMessage("msg-prior-final", "prior final", "msg-prior-user", "stop"),
        ]);
        server.SetTurnsPayload(server.SessionId, new
        {
            turns = new[]
            {
                new
                {
                    id = "turn:msg-prior-user",
                    startMessageID = "msg-prior-user",
                    intermediateMessageIDs = new[] { "msg-prior-tool" },
                    compactionBoundaryMessageIDs = Array.Empty<string>(),
                    finalOutputMessageID = "msg-prior-final",
                    status = "complete",
                },
            },
        });
        await using var session = await server.CreateSessionAsync();
        Assert.Single(session.WorkBoundaries);
        var gate = server.DelayNextPromptAsyncRequest();
        var submitTask = session.SubmitAsync("next prompt after deletion");

        try
        {
            await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.NotNull(server.LastPromptBodyJson);
            using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
            var nextPromptMessageId = prompt.RootElement.GetProperty("messageID").GetString();
            Assert.False(string.IsNullOrWhiteSpace(nextPromptMessageId));

            server.SetMessages(session.SessionId,
            [
                server.CreateUserMessage("msg-prior-user", "prior prompt"),
                server.CreateAssistantMessage("msg-prior-final", "prior final", "msg-prior-user", "stop"),
                server.CreateUserMessage(nextPromptMessageId!, "next prompt after deletion"),
            ]);
            server.SetTurnsPayload(session.SessionId, new
            {
                turns = new[]
                {
                    new
                    {
                        id = "turn:msg-prior-user",
                        startMessageID = "msg-prior-user",
                        intermediateMessageIDs = new[] { "msg-prior-tool" },
                        compactionBoundaryMessageIDs = Array.Empty<string>(),
                        finalOutputMessageID = (string?)"msg-prior-final",
                        status = "complete",
                    },
                    new
                    {
                        id = $"turn:{nextPromptMessageId}",
                        startMessageID = nextPromptMessageId,
                        intermediateMessageIDs = new[] { "msg-current-missing" },
                        compactionBoundaryMessageIDs = Array.Empty<string>(),
                        finalOutputMessageID = (string?)null,
                        status = "incomplete",
                    },
                },
            });
            server.SetStatus(session.SessionId, new { type = "busy" });
            gate.Release();
            await submitTask;
            server.PushEvent("message.removed", new
            {
                sessionID = session.SessionId,
                messageID = "msg-prior-tool",
            });
            await WaitUntilAsync(
                () => !session.Messages.Any(message => string.Equals(message.Id, "msg-prior-tool", StringComparison.Ordinal)),
                TimeSpan.FromSeconds(3));

            await WaitUntilAfterPushingMessageUpdateAsync(
                server,
                session,
                () => session.Messages.Any(message => string.Equals(message.Id, nextPromptMessageId, StringComparison.Ordinal))
                    && session.WorkBoundaries.Count == 0,
                TimeSpan.FromSeconds(10));
        }
        finally
        {
            gate.Release();
        }
    }

    [Fact]
    public async Task RuntimeClearsPriorWorkBoundariesWhenBoundedTurnFactsBecomeEmpty()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-prior-user", "prior prompt"),
            server.CreateAssistantMessage("msg-prior-final", "prior final", "msg-prior-user", "stop"),
        ]);
        server.SetTurnsPayload(server.SessionId, new
        {
            turns = new[]
            {
                new
                {
                    id = "turn:msg-prior-user",
                    startMessageID = "msg-prior-user",
                    intermediateMessageIDs = Array.Empty<string>(),
                    compactionBoundaryMessageIDs = Array.Empty<string>(),
                    finalOutputMessageID = "msg-prior-final",
                    status = "complete",
                },
            },
        });
        await using var session = await server.CreateSessionAsync();
        Assert.Single(session.WorkBoundaries);

        server.SetTurnsPayload(session.SessionId, new { turns = Array.Empty<object>() });
        server.PushEvent("message.updated", new { sessionID = session.SessionId });

        await WaitUntilAfterPushingMessageUpdateAsync(
            server,
            session,
            () => session.WorkBoundaries.Count == 0
                  && session.Capabilities.AuthoritativeWorkBoundariesRouteState == OpenCodeRuntimeRouteSupport.Supported,
            TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task RuntimeClearsPriorWorkBoundariesWhenStartingNewConversation()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-prior-user", "prior prompt"),
            server.CreateAssistantMessage("msg-prior-final", "prior final", "msg-prior-user", "stop"),
        ]);
        server.SetTurnsPayload(server.SessionId, new
        {
            turns = new[]
            {
                new
                {
                    id = "turn:msg-prior-user",
                    startMessageID = "msg-prior-user",
                    intermediateMessageIDs = Array.Empty<string>(),
                    compactionBoundaryMessageIDs = Array.Empty<string>(),
                    finalOutputMessageID = "msg-prior-final",
                    status = "complete",
                },
            },
        });
        await using var session = await server.CreateSessionAsync();
        Assert.Single(session.WorkBoundaries);

        await session.StartNewConversationAsync();

        Assert.Empty(session.WorkBoundaries);
        Assert.Empty(session.Messages);
    }

    [Fact]
    public async Task RuntimeKeepsNonTerminalToolTurnBusyAndRejectsOverlappingPrompt()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();

        await session.SubmitAsync("use some tools");
        Assert.NotNull(server.LastPromptBodyJson);
        using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
        var promptMessageId = prompt.RootElement.GetProperty("messageID").GetString();
        Assert.False(string.IsNullOrWhiteSpace(promptMessageId));

        server.SetMessages(session.SessionId,
        [
            server.CreateUserMessage(promptMessageId!, "use some tools"),
            server.CreateAssistantMessage("msg-tool-plan", "I'll run a simple workspace-safe command to exercise the tool path.", promptMessageId, "tool-calls"),
            server.CreateToolMessage("msg-tool-result", "call-tool", "bash", "completed"),
        ]);
        server.SetStatus(session.SessionId, new { type = "idle" });
        server.PushEvent("message.updated", new { sessionID = session.SessionId });
        server.PushEvent("session.idle", new { sessionID = session.SessionId });

        await WaitUntilAfterPushingMessageUpdateAsync(
            server,
            session,
            () => session.State == OpenCodeSessionState.Running
                  && session.StatusText == "Working",
            TimeSpan.FromSeconds(10));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => session.SubmitAsync("test"));
        Assert.Contains("Prompt submission is not allowed", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RuntimeShowsStartingResponseBeforeAssistantActivity()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();

        await session.SubmitAsync("start the answer");
        Assert.NotNull(server.LastPromptBodyJson);
        using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
        var promptMessageId = prompt.RootElement.GetProperty("messageID").GetString();
        Assert.False(string.IsNullOrWhiteSpace(promptMessageId));

        server.SetMessages(session.SessionId, [server.CreateUserMessage(promptMessageId!, "start the answer")]);
        server.SetStatus(session.SessionId, new { type = "idle" });

        await WaitUntilAfterPushingMessageUpdateAsync(
            server,
            session,
            () => session.State == OpenCodeSessionState.Running
                  && session.StatusText == "Starting response",
            TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task RuntimeSettlesSubsequentNonPromptBusyCycleFromCanonicalIdleStatus()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();

        server.SetStatus(session.SessionId, new { type = "busy" });
        server.PushCurrentStatusEvent(session.SessionId);
        await WaitUntilAsync(
            () => session.State == OpenCodeSessionState.Running && session.IsBusy,
            TimeSpan.FromSeconds(3));

        server.SetStatus(session.SessionId, new { type = "idle" });
        server.PushCurrentStatusEvent(session.SessionId);
        await WaitUntilAsync(
            () => session.State == OpenCodeSessionState.Ready && !session.IsBusy,
            TimeSpan.FromSeconds(3));

        server.SetStatus(session.SessionId, new { type = "busy" });
        server.PushCurrentStatusEvent(session.SessionId);
        await WaitUntilAsync(
            () => session.State == OpenCodeSessionState.Running && session.IsBusy,
            TimeSpan.FromSeconds(3));

        server.SetStatus(session.SessionId, new { type = "idle" });
        server.PushCurrentStatusEvent(session.SessionId);
        await WaitUntilAsync(
            () => session.State == OpenCodeSessionState.Ready && !session.IsBusy,
            TimeSpan.FromSeconds(3));
    }

    [Fact]
    public async Task RuntimeUsesObservableAssistantTextForBusyStatus()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();

        server.SetMessages(session.SessionId,
        [
            server.CreateUserMessage("msg-user", "explain"),
            server.CreateAssistantMessage("msg-assistant", "Streaming answer", "msg-user"),
        ]);
        server.SetStatus(session.SessionId, new { type = "busy" });

        await WaitUntilAfterPushingMessageUpdateAsync(
            server,
            session,
            () => session.State == OpenCodeSessionState.Running
                  && session.StatusText == "Responding",
            TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task RuntimeUsesObservableReasoningForBusyStatus()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();

        server.SetMessages(session.SessionId,
        [
            server.CreateUserMessage("msg-user", "think"),
            server.CreateReasoningMessage("msg-reasoning", "Considering options", "msg-user"),
        ]);
        server.SetStatus(session.SessionId, new { type = "busy" });

        await WaitUntilAfterPushingMessageUpdateAsync(
            server,
            session,
            () => session.State == OpenCodeSessionState.Running
                  && session.StatusText == "Thinking",
            TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task RuntimeShowsCompactingContextForCurrentTurnCompactionActivity()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();

        server.SetMessages(session.SessionId,
        [
            server.CreateUserMessage("msg-user", "continue after overflow"),
            server.CreateAssistantMessage("msg-pre", "Preparing compaction", "msg-user", "tool-calls"),
            server.CreateCompactionMessage("msg-compact", "marker-1", "tail-1", overflow: true),
            server.CreateSummaryMessage("msg-summary", "Streaming summary", "msg-compact", finishReason: null),
        ]);
        server.SetStatus(session.SessionId, new { type = "busy" });

        await WaitUntilAfterPushingMessageUpdateAsync(
            server,
            session,
            () => session.State == OpenCodeSessionState.Running
                  && session.StatusText == "Compacting context",
            TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task RuntimeUsesLatestPostCompactionAssistantTextForBusyStatus()
    {
        await AssertRuntimeBusyStatusForMessagesAsync(
            "Responding",
            server =>
            [
                server.CreateUserMessage("msg-user", "continue after overflow"),
                server.CreateAssistantMessage("msg-pre", "Preparing compaction", "msg-user", "tool-calls"),
                server.CreateCompactionMessage("msg-compact", "marker-1", "tail-1", overflow: true),
                server.CreateSummaryMessage("msg-summary", "Streaming summary", "msg-compact"),
                server.CreateAssistantMessage("msg-post", "Continuing with the answer", "msg-summary"),
            ]);
    }

    [Fact]
    public async Task RuntimeUsesLatestPostCompactionReasoningForBusyStatus()
    {
        await AssertRuntimeBusyStatusForMessagesAsync(
            "Thinking",
            server =>
            [
                server.CreateUserMessage("msg-user", "continue after overflow"),
                server.CreateAssistantMessage("msg-pre", "Preparing compaction", "msg-user", "tool-calls"),
                server.CreateCompactionMessage("msg-compact", "marker-1", "tail-1", overflow: true),
                server.CreateSummaryMessage("msg-summary", "Streaming summary", "msg-compact"),
                server.CreateReasoningMessage("msg-post-reasoning", "Considering the compacted context", "msg-summary"),
            ]);
    }

    [Fact]
    public async Task RuntimeUsesLatestPostCompactionRunningToolForBusyStatus()
    {
        await AssertRuntimeBusyStatusForMessagesAsync(
            "Using tools",
            server =>
            [
                server.CreateUserMessage("msg-user", "continue after overflow"),
                server.CreateAssistantMessage("msg-pre", "Preparing compaction", "msg-user", "tool-calls"),
                server.CreateCompactionMessage("msg-compact", "marker-1", "tail-1", overflow: true),
                server.CreateSummaryMessage("msg-summary", "Streaming summary", "msg-compact"),
                server.CreateToolMessage("msg-post-tool", "call-tool", "bash", "running"),
            ]);
    }

    [Theory]
    [InlineData("completed-tool")]
    [InlineData("replay-wait")]
    [InlineData("continue-wait")]
    [InlineData("ambiguous-assistant")]
    public async Task RuntimeUsesWorkingForPostCompactionContinuationWaits(string scenario)
    {
        await AssertRuntimeBusyStatusForMessagesAsync(
            "Working",
            server =>
            {
                var prefix = new object[]
                {
                    server.CreateUserMessage("msg-user", "continue after overflow"),
                    server.CreateAssistantMessage("msg-pre", "Preparing compaction", "msg-user", "tool-calls"),
                    server.CreateCompactionMessage("msg-compact", "marker-1", "tail-1", overflow: true),
                    server.CreateSummaryMessage("msg-summary", "Streaming summary", "msg-compact"),
                };

                var tail = scenario switch
                {
                    "completed-tool" => server.CreateToolMessage("msg-post-tool", "call-tool", "bash", "completed"),
                    "replay-wait" => server.CreateReplayMessage("msg-replay", "continue after overflow", "msg-user"),
                    "continue-wait" => server.CreateSyntheticContinueMessage("msg-continue"),
                    "ambiguous-assistant" => server.CreateAssistantMessage("msg-empty-assistant", string.Empty, "msg-summary"),
                    _ => throw new ArgumentOutOfRangeException(nameof(scenario), scenario, null),
                };

                return prefix.Append(tail).ToArray();
            });
    }

    [Fact]
    public async Task RuntimeDoesNotUsePreviousTurnCompactionForLaterRealUserPrompt()
    {
        await AssertRuntimeBusyStatusForMessagesAsync(
            "Starting response",
            server =>
            [
                server.CreateUserMessage("msg-first-user", "continue after overflow"),
                server.CreateAssistantMessage("msg-pre", "Preparing compaction", "msg-first-user", "tool-calls"),
                server.CreateCompactionMessage("msg-compact", "marker-1", "tail-1", overflow: true),
                server.CreateSummaryMessage("msg-summary", "Streaming summary", "msg-compact"),
                server.CreateUserMessage("msg-second-user", "now answer this"),
            ]);
    }

    [Fact]
    public async Task RuntimeRejectsWorkBoundaryFinalOutputAfterInterveningUserPrompt()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();

        server.SetMessages(session.SessionId,
        [
            server.CreateUserMessage("msg-first-user", "use some tools"),
            server.CreateAssistantMessage("msg-tool-plan", "I'll run a tool", "msg-first-user", "tool-calls"),
            server.CreateToolMessage("msg-tool-result", "call-tool", "bash", "completed"),
            server.CreateUserMessage("msg-second-user", "test"),
            server.CreateAssistantMessage("msg-second-answer", "pong", "msg-second-user", "stop"),
        ]);
        server.SetTurnsPayload(session.SessionId, new
        {
            turns = new[]
            {
                new
                {
                    id = "turn:msg-first-user",
                    startMessageID = "msg-first-user",
                    intermediateMessageIDs = new[] { "msg-tool-plan", "msg-tool-result" },
                    compactionBoundaryMessageIDs = Array.Empty<string>(),
                    finalOutputMessageID = "msg-second-answer",
                    status = "complete",
                },
            },
        });
        server.SetStatus(session.SessionId, new { type = "idle" });
        server.PushEvent("message.updated", new { sessionID = session.SessionId });
        server.PushEvent("session.idle", new { sessionID = session.SessionId });

        await WaitUntilAfterPushingMessageUpdateAsync(
            server,
            session,
            () => session.Messages.Any(message => message.Id == "msg-second-answer"),
            TimeSpan.FromSeconds(10));

        Assert.Empty(session.WorkBoundaries);
        Assert.Contains(session.Messages, message => message.Id == "msg-tool-result");
        Assert.Contains(session.Messages, message => message.Id == "msg-second-answer");
    }

    [Fact]
    public async Task RuntimeRejectsWorkBoundaryFinalOutputThatIsStillCallingTools()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();

        server.SetMessages(session.SessionId,
        [
            server.CreateUserMessage("msg-user", "run some tools"),
            server.CreateAssistantMessage("msg-tool-plan", "I'll exercise a few safe workspace inspection tools and report what they return.", "msg-user", "tool-calls"),
            server.CreateToolMessage("msg-tool-result", "call-tool", "bash", "completed"),
        ]);
        server.SetTurnsPayload(session.SessionId, new
        {
            turns = new[]
            {
                new
                {
                    id = "turn:msg-user",
                    startMessageID = "msg-user",
                    intermediateMessageIDs = new[] { "msg-tool-result" },
                    compactionBoundaryMessageIDs = Array.Empty<string>(),
                    finalOutputMessageID = "msg-tool-plan",
                    status = "complete",
                },
            },
        });
        server.SetStatus(session.SessionId, new { type = "idle" });
        server.PushEvent("message.updated", new { sessionID = session.SessionId });
        server.PushEvent("session.idle", new { sessionID = session.SessionId });

        await WaitUntilAfterPushingMessageUpdateAsync(
            server,
            session,
            () => session.Messages.Any(message => message.Id == "msg-tool-result"),
            TimeSpan.FromSeconds(10));

        Assert.Empty(session.WorkBoundaries);
        Assert.Contains(session.Messages, message => message.Id == "msg-tool-plan");
        Assert.Contains(session.Messages, message => message.Id == "msg-tool-result");
    }

    [Fact]
    public async Task RuntimeRejectsWorkBoundaryFinalOutputThatDuplicatesToolPreamble()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();

        server.SetMessages(session.SessionId,
        [
            server.CreateUserMessage("msg-user", "use some tools"),
            server.CreateAssistantMessage("msg-tool-plan", "I'll exercise a few safe read-only workspace tools and report what they show.", "msg-user", "tool-calls"),
            server.CreateToolMessage("msg-tool-result", "call-tool", "bash", "completed"),
            server.CreateAssistantMessage("msg-duplicate-preamble", "I'll exercise a few safe read-only workspace tools and report what they show.", "msg-user"),
        ]);
        server.SetTurnsPayload(session.SessionId, new
        {
            turns = new[]
            {
                new
                {
                    id = "turn:msg-user",
                    startMessageID = "msg-user",
                    intermediateMessageIDs = new[] { "msg-tool-plan", "msg-tool-result" },
                    compactionBoundaryMessageIDs = Array.Empty<string>(),
                    finalOutputMessageID = "msg-duplicate-preamble",
                    status = "complete",
                },
            },
        });
        server.SetStatus(session.SessionId, new { type = "idle" });
        server.PushEvent("message.updated", new { sessionID = session.SessionId });
        server.PushEvent("session.idle", new { sessionID = session.SessionId });

        await WaitUntilAfterPushingMessageUpdateAsync(
            server,
            session,
            () => session.State == OpenCodeSessionState.Running
                && session.Messages.Any(message => message.Id == "msg-duplicate-preamble"),
            TimeSpan.FromSeconds(10));

        Assert.Empty(session.WorkBoundaries);
        Assert.Equal(OpenCodeSessionState.Running, session.State);
        Assert.Contains(session.Messages, message => message.Id == "msg-tool-plan");
        Assert.Contains(session.Messages, message => message.Id == "msg-tool-result");
        Assert.Contains(session.Messages, message => message.Id == "msg-duplicate-preamble");
    }

    [Fact]
    public async Task RuntimeCommandAndShellCreateSessionOnDemand()
    {
        using (var commandServer = new FakeOpenCodeServer())
        {
            await using var commandSession = await commandServer.CreateSessionAsync(createSessionOnStart: false);

            await ((IOpenCodeCommandSession)commandSession).ExecuteCommandAsync(new OpenCodeCommandInvocation("review", "branch"));

            Assert.Equal(commandServer.SessionId, commandSession.SessionId);
            Assert.Equal(1, commandServer.CreateSessionRequestCount);
            Assert.NotNull(commandServer.LastCommandBodyJson);
        }

        using (var shellServer = new FakeOpenCodeServer())
        {
            await using var shellSession = await shellServer.CreateSessionAsync(createSessionOnStart: false);

            await ((IOpenCodeShellCommandSession)shellSession).ExecuteShellCommandAsync(new OpenCodeShellCommandInvocation("dotnet test"));

            Assert.Equal(shellServer.SessionId, shellSession.SessionId);
            Assert.Equal(1, shellServer.CreateSessionRequestCount);
            Assert.NotNull(shellServer.LastShellBodyJson);
        }
    }

    [Fact]
    public async Task RuntimeLoadsReadOnlyTodoItemsOnInitialRefresh()
    {
        using var server = new FakeOpenCodeServer();
        server.SetTodos(server.SessionId,
        [
            new { content = "Inspect current contracts", status = "in_progress", priority = "high" },
            new { content = "Update docs", status = "completed", priority = "medium" },
            new { content = "Skip stale path", status = "cancelled", priority = "low" },
        ]);

        await using var session = await server.CreateSessionAsync();

        Assert.True(session.Capabilities.SupportsTaskProgress);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Supported, session.Capabilities.TaskProgressRouteState);
        Assert.Collection(
            session.TodoItems,
            item =>
            {
                Assert.Equal("Inspect current contracts", item.Content);
                Assert.Equal(OpenCodeTodoStatus.InProgress, item.Status);
                Assert.Equal(OpenCodeTodoPriority.High, item.Priority);
            },
            item =>
            {
                Assert.Equal("Update docs", item.Content);
                Assert.Equal(OpenCodeTodoStatus.Completed, item.Status);
                Assert.Equal(OpenCodeTodoPriority.Medium, item.Priority);
            },
            item =>
            {
                Assert.Equal("Skip stale path", item.Content);
                Assert.Equal(OpenCodeTodoStatus.Cancelled, item.Status);
                Assert.Equal(OpenCodeTodoPriority.Low, item.Priority);
            });
    }

    [Fact]
    public async Task RuntimeKeepsTaskProgressCapabilityForEmptyTodoRouteResponse()
    {
        using var server = new FakeOpenCodeServer();

        await using var session = await server.CreateSessionAsync();

        Assert.True(session.Capabilities.SupportsTaskProgress);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Supported, session.Capabilities.TaskProgressRouteState);
        Assert.Empty(session.TodoItems);
        Assert.Empty(session.Capabilities.TodoItems);
    }

    [Theory]
    [InlineData("todo")]
    [InlineData("items")]
    public async Task RuntimeParsesAlternateTodoPayloadShapes(string propertyName)
    {
        using var server = new FakeOpenCodeServer();
        server.SetTodoPayload(server.SessionId, propertyName == "todo"
            ? new { todo = new[] { new { content = "Review rail layout", status = "active", priority = "urgent" } } }
            : new { items = new[] { new { content = "Review rail layout", status = "active", priority = "urgent" } } });

        await using var session = await server.CreateSessionAsync();

        var item = Assert.Single(session.TodoItems);
        Assert.Equal("Review rail layout", item.Content);
        Assert.Equal(OpenCodeTodoStatus.InProgress, item.Status);
        Assert.Equal(OpenCodeTodoPriority.High, item.Priority);
    }

    [Fact]
    public async Task RuntimeAppliesTodoUpdatedEventsAsTaskProgressChanges()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();

        server.PushEvent("todo.updated", new
        {
            sessionID = session.SessionId,
            todos = new object[]
            {
                new { content = "Run focused tests", status = "failed", priority = "urgent" },
                new { content = "Unknown future status", status = "blocked", priority = "later" },
            },
        });

        await WaitUntilAsync(
            () => session.TodoItems.Count == 2,
            TimeSpan.FromSeconds(3));

        Assert.True(session.Capabilities.SupportsTaskProgress);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Supported, session.Capabilities.TaskProgressRouteState);
        Assert.Equal(OpenCodeTodoStatus.Failed, session.TodoItems[0].Status);
        Assert.Equal(OpenCodeTodoPriority.High, session.TodoItems[0].Priority);
        Assert.Equal(OpenCodeTodoStatus.Unknown, session.TodoItems[1].Status);
        Assert.Equal("blocked", session.TodoItems[1].RawStatus);
        Assert.Equal(OpenCodeTodoPriority.Unknown, session.TodoItems[1].Priority);
        Assert.Equal("later", session.TodoItems[1].RawPriority);
    }

    [Fact]
    public async Task RuntimeIgnoresTodoUpdatedEventsForOtherSessions()
    {
        using var server = new FakeOpenCodeServer();
        server.SetTodos(server.SessionId, [new { content = "Keep current todo", status = "pending", priority = "low" }]);
        await using var session = await server.CreateSessionAsync();

        server.PushEvent("todo.updated", new
        {
            sessionID = "ses-other",
            todos = new[] { new { content = "Wrong session todo", status = "completed", priority = "high" } },
        });
        await Task.Delay(300);

        var item = Assert.Single(session.TodoItems);
        Assert.Equal("Keep current todo", item.Content);
        Assert.Equal(OpenCodeTodoStatus.Pending, item.Status);
    }

    [Fact]
    public async Task RuntimeDisablesTaskProgressWhenTodoRouteIsUnsupported()
    {
        using var server = new FakeOpenCodeServer();
        server.DisableTodoRoute();

        await using var session = await server.CreateSessionAsync();

        Assert.False(session.Capabilities.SupportsTaskProgress);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Unsupported, session.Capabilities.TaskProgressRouteState);
        Assert.Empty(session.TodoItems);
        Assert.Empty(session.Capabilities.TodoItems);
    }

    [Fact]
    public async Task RuntimeMapsAuthoritativeTurnsRouteWhenPresent()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-start", "Start work"),
            server.CreateAssistantMessage("msg-tool", "working", "msg-start"),
            server.CreateAssistantMessage("msg-final", "Final answer", "msg-start", "end_turn"),
        ]);
        server.SetTurnsPayload(server.SessionId, new
        {
            turns = new[]
            {
                new
                {
                    id = "turn:msg-start",
                    startMessageID = "msg-start",
                    intermediateMessageIDs = new[] { "msg-tool" },
                    compactionBoundaryMessageIDs = Array.Empty<string>(),
                    finalOutputMessageID = "msg-final",
                    status = "complete",
                },
            },
        });

        await using var session = await server.CreateSessionAsync();

        Assert.True(session.Capabilities.SupportsAuthoritativeWorkBoundaries);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Supported, session.Capabilities.AuthoritativeWorkBoundariesRouteState);
        var boundary = Assert.Single(session.WorkBoundaries);
        Assert.Equal("turn:msg-start", boundary.WorkId);
        Assert.Equal("msg-start", boundary.StartMessageId);
        Assert.Equal(["msg-tool"], boundary.IntermediateMessageIds);
        Assert.Equal("msg-final", boundary.FinalOutputMessageId);
        Assert.Equal(OpenCodeTranscriptWorkBoundaryStatus.Complete, boundary.Status);
    }

    [Fact]
    public async Task RuntimeAcceptsAuthoritativeTurnsWhenImplicitFinalOutputIsPresent()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-start", "Start work"),
            server.CreateAssistantMessage("msg-final", "Final answer", "msg-start"),
        ]);
        server.SetTurnsPayload(server.SessionId, new
        {
            turns = new[]
            {
                new
                {
                    id = "turn:msg-start",
                    startMessageID = "msg-start",
                    intermediateMessageIDs = Array.Empty<string>(),
                    compactionBoundaryMessageIDs = Array.Empty<string>(),
                    finalOutputMessageID = "msg-final",
                    status = "complete",
                },
            },
        });

        await using var session = await server.CreateSessionAsync();

        Assert.True(session.Capabilities.SupportsAuthoritativeWorkBoundaries);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Supported, session.Capabilities.AuthoritativeWorkBoundariesRouteState);
        var boundary = Assert.Single(session.WorkBoundaries);
        Assert.Equal("msg-start", boundary.StartMessageId);
        Assert.Equal("msg-final", boundary.FinalOutputMessageId);
        Assert.Equal(OpenCodeTranscriptWorkBoundaryStatus.Complete, boundary.Status);
        Assert.Equal(OpenCodeSessionState.Ready, session.State);
    }

    [Fact]
    public async Task RuntimeRejectsAuthoritativeTurnsWhenFinalOutputHasUnknownFinishReason()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-start", "Start work"),
            server.CreateAssistantMessage("msg-final", "Final answer", "msg-start", "unknown"),
        ]);
        server.SetTurnsPayload(server.SessionId, new
        {
            turns = new[]
            {
                new
                {
                    id = "turn:msg-start",
                    startMessageID = "msg-start",
                    intermediateMessageIDs = Array.Empty<string>(),
                    compactionBoundaryMessageIDs = Array.Empty<string>(),
                    finalOutputMessageID = "msg-final",
                    status = "complete",
                },
            },
        });

        await using var session = await server.CreateSessionAsync();

        Assert.False(session.Capabilities.SupportsAuthoritativeWorkBoundaries);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Unknown, session.Capabilities.AuthoritativeWorkBoundariesRouteState);
        Assert.Empty(session.WorkBoundaries);
        Assert.Equal(OpenCodeSessionState.Running, session.State);
        Assert.Equal("Responding", session.StatusText);
        Assert.Contains(session.ExportDiagnosticSnapshot().Events, entry => entry.Kind == "transcript-window" && entry.Action == "facts-invalid");
    }

    [Theory]
    [InlineData("missing-final-output-property")]
    [InlineData("stale-final-output-id")]
    [InlineData("stale-intermediate-id")]
    public async Task RuntimeRejectsAuthoritativeTurnsWhenCompleteTurnReferencesMissingIds(string shape)
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-start", "Start work"),
            server.CreateAssistantMessage("msg-tool", "working", "msg-start", "tool-calls"),
            server.CreateAssistantMessage("msg-final", "Final answer", "msg-start", "stop"),
        ]);
        server.SetTurnsPayload(server.SessionId, shape switch
        {
            "missing-final-output-property" => new
            {
                turns = new[]
                {
                    new
                    {
                        id = "turn:msg-start",
                        startMessageID = "msg-start",
                        intermediateMessageIDs = new[] { "msg-tool" },
                        compactionBoundaryMessageIDs = Array.Empty<string>(),
                        status = "complete",
                    },
                },
            },
            "stale-final-output-id" => new
            {
                turns = new[]
                {
                    new
                    {
                        id = "turn:msg-start",
                        startMessageID = "msg-start",
                        intermediateMessageIDs = new[] { "msg-tool" },
                        compactionBoundaryMessageIDs = Array.Empty<string>(),
                        finalOutputMessageID = "msg-stale-final",
                        status = "complete",
                    },
                },
            },
            "stale-intermediate-id" => new
            {
                turns = new[]
                {
                    new
                    {
                        id = "turn:msg-start",
                        startMessageID = "msg-start",
                        intermediateMessageIDs = new[] { "msg-tool", "msg-stale-tool" },
                        compactionBoundaryMessageIDs = Array.Empty<string>(),
                        finalOutputMessageID = "msg-final",
                        status = "complete",
                    },
                },
            },
            _ => throw new ArgumentOutOfRangeException(nameof(shape), shape, null),
        });

        await using var session = await server.CreateSessionAsync();

        Assert.False(session.Capabilities.SupportsAuthoritativeWorkBoundaries);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Unknown, session.Capabilities.AuthoritativeWorkBoundariesRouteState);
        Assert.Empty(session.WorkBoundaries);
        Assert.Contains(session.ExportDiagnosticSnapshot().Events, entry => entry.Kind == "transcript-window" && entry.Action == "facts-invalid");
    }

    [Fact]
    public async Task RuntimeRejectsAuthoritativeTurnsWhenFinalOutputParentChainDoesNotReachPrompt()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-start", "Start work"),
            server.CreateAssistantMessage("msg-final", "Final answer", "msg-missing-parent", "stop"),
        ]);
        server.SetTurnsPayload(server.SessionId, new
        {
            turns = new[]
            {
                new
                {
                    id = "turn:msg-start",
                    startMessageID = "msg-start",
                    intermediateMessageIDs = Array.Empty<string>(),
                    compactionBoundaryMessageIDs = Array.Empty<string>(),
                    finalOutputMessageID = "msg-final",
                    status = "complete",
                },
            },
        });

        await using var session = await server.CreateSessionAsync();

        Assert.False(session.Capabilities.SupportsAuthoritativeWorkBoundaries);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Unknown, session.Capabilities.AuthoritativeWorkBoundariesRouteState);
        Assert.Empty(session.WorkBoundaries);
        Assert.Contains(session.ExportDiagnosticSnapshot().Events, entry => entry.Kind == "transcript-window" && entry.Action == "facts-invalid");
    }

    [Fact]
    public async Task RuntimeIgnoresUnsupportedLegacyTurnsRoute()
    {
        using var server = new FakeOpenCodeServer();
        server.DisableTurnsRoute();

        await using var session = await server.CreateSessionAsync();

        Assert.True(session.Capabilities.SupportsAuthoritativeWorkBoundaries);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Supported, session.Capabilities.AuthoritativeWorkBoundariesRouteState);
        Assert.Empty(session.WorkBoundaries);
        Assert.Equal(0, server.CountRequests($"/session/{session.SessionId}/turns"));
        Assert.True(server.CountRequests($"/session/{session.SessionId}/transcript_window") > 0);
    }

    [Fact]
    public async Task RuntimeFailsClosedWhenTurnsRouteFactsAreInconsistent()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId, [server.CreateUserMessage("msg-start", "Start work")]);
        server.SetTurnsPayload(server.SessionId, new
        {
            turns = new[]
            {
                new
                {
                    id = "turn:msg-start",
                    startMessageID = "msg-start",
                    intermediateMessageIDs = new[] { "msg-missing" },
                    compactionBoundaryMessageIDs = Array.Empty<string>(),
                    finalOutputMessageID = "msg-final",
                    status = "complete",
                },
            },
        });

        await using var session = await server.CreateSessionAsync();

        Assert.False(session.Capabilities.SupportsAuthoritativeWorkBoundaries);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Unknown, session.Capabilities.AuthoritativeWorkBoundariesRouteState);
        Assert.Empty(session.WorkBoundaries);
        Assert.Equal("msg-start", Assert.Single(session.Messages).Id);
    }

    [Fact]
    public async Task RuntimeFailsClosedWhenEmbeddedTurnPayloadIsMalformed()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId, [server.CreateUserMessage("msg-start", "Start work")]);
        server.SetTurnsPayload(server.SessionId, new { turns = new object[] { "not-a-turn-object" } });

        var error = await Assert.ThrowsAsync<InvalidDataException>(() => server.CreateSessionAsync());

        Assert.Contains("turn must be an object", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task RuntimeIgnoresInvalidLegacyTurnsRouteJson()
    {
        using var server = new FakeOpenCodeServer();
        server.SetTurnsRawJson(server.SessionId, "{");

        await using var session = await server.CreateSessionAsync();

        Assert.Equal(OpenCodeSessionState.Ready, session.State);
        Assert.Null(session.LastError);
        Assert.True(session.Capabilities.SupportsAuthoritativeWorkBoundaries);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Supported, session.Capabilities.AuthoritativeWorkBoundariesRouteState);
        Assert.Empty(session.WorkBoundaries);
        Assert.Equal(0, server.CountRequests($"/session/{session.SessionId}/turns"));
    }

    [Fact]
    public async Task RestoredExistingSessionDoesNotCallFailingLegacyTurnsRoute()
    {
        using var server = new FakeOpenCodeServer();
        var existingSessionId = server.SessionId;
        server.SetMessages(existingSessionId,
        [
            server.CreateUserMessage("msg-restored-user", "restore this conversation"),
            server.CreateAssistantMessage("msg-restored-assistant", "Restored answer", "msg-restored-user", "stop"),
        ]);
        server.SetStatus(existingSessionId, new { type = "idle" });
        server.FailTurnsRouteWithServerError();

        await using var session = await server.CreateSessionAsync(
            existingSessionId: existingSessionId,
            createSessionOnStart: false);

        Assert.Equal(existingSessionId, session.SessionId);
        Assert.Equal(0, server.CreateSessionRequestCount);
        Assert.True(server.CountRequests($"/session/{existingSessionId}") > 0);
        Assert.True(server.CountRequests($"/session/{existingSessionId}/transcript_window") > 0);
        Assert.Equal(0, server.CountRequests($"/session/{existingSessionId}/turns"));
        Assert.Contains(session.Messages, message => message.Id == "msg-restored-user");
        Assert.Contains(session.Messages, message => message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "Restored answer"));
        Assert.Equal(OpenCodeSessionState.Ready, session.State);
        Assert.Null(session.LastError);
        Assert.True(session.Capabilities.SupportsAuthoritativeWorkBoundaries);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Supported, session.Capabilities.AuthoritativeWorkBoundariesRouteState);
        Assert.Empty(session.WorkBoundaries);
    }

    [Fact]
    public async Task RuntimeFailsClosedForUnrelatedUserMessagesInTurnFacts()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-start", "Start work"),
            server.CreateUserMessage("msg-other-user", "Do not hide me"),
            server.CreateAssistantMessage("msg-final", "Final answer", "msg-start", "end_turn"),
        ]);
        server.SetTurnsPayload(server.SessionId, new
        {
            turns = new[]
            {
                new
                {
                    id = "turn:msg-start",
                    startMessageID = "msg-start",
                    intermediateMessageIDs = new[] { "msg-other-user" },
                    compactionBoundaryMessageIDs = Array.Empty<string>(),
                    finalOutputMessageID = "msg-final",
                    status = "complete",
                },
            },
        });

        await using var session = await server.CreateSessionAsync();

        Assert.False(session.Capabilities.SupportsAuthoritativeWorkBoundaries);
        Assert.Empty(session.WorkBoundaries);
        Assert.Equal(3, session.Messages.Count);
    }

    [Fact]
    public async Task RuntimeMalformedAuthoritativeTurnsFaultGenerationWithoutRecovery()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-start", "Start work"),
            server.CreateAssistantMessage("msg-final", "Final answer", "msg-start", "end_turn"),
        ]);
        server.SetTurnsPayload(server.SessionId, new
        {
            turns = new[]
            {
                new
                {
                    id = "turn:msg-start",
                    startMessageID = "msg-start",
                    intermediateMessageIDs = Array.Empty<string>(),
                    compactionBoundaryMessageIDs = Array.Empty<string>(),
                    finalOutputMessageID = "msg-final",
                    status = "complete",
                },
            },
        });
        await using var session = await server.CreateSessionAsync();

        Assert.True(session.Capabilities.SupportsAuthoritativeWorkBoundaries);
        Assert.Single(session.WorkBoundaries);

        server.SetTurnsPayload(server.SessionId, new
        {
            turns = new[]
            {
                new
                {
                    id = "turn:msg-start",
                    startMessageID = "msg-start",
                    intermediateMessageIDs = new object[] { 42 },
                    compactionBoundaryMessageIDs = Array.Empty<string>(),
                    finalOutputMessageID = "msg-final",
                    status = "complete",
                },
            },
        });
        server.PushEvent("message.updated", new { sessionID = session.SessionId });

        await WaitUntilAsync(
            () => session.State == OpenCodeSessionState.Faulted
                && session.LastError?.Contains("intermediateMessageIDs", StringComparison.Ordinal) == true,
            TimeSpan.FromSeconds(3));
        Assert.True(session.Capabilities.SupportsAuthoritativeWorkBoundaries);
        Assert.Single(session.WorkBoundaries);
    }

    [Fact]
    public async Task AssistantTextWithoutExplicitFormatDefaultsToMarkdown()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();

        server.SetMessages(session.SessionId, [server.CreateAssistantMessage("msg_markdown", "# Ready")]);
        server.PushEvent("message.updated", new
        {
            sessionID = session.SessionId,
        });

        await WaitUntilAsync(
            () => session.Messages.Any(message =>
                message.Parts.OfType<OpenCodeTextMessagePart>().Any(part =>
                    part.Text == "# Ready" && part.Format == OpenCodeTextFormat.Markdown)),
            TimeSpan.FromSeconds(3));

        Assert.True(session.Capabilities.SupportsMarkdown);
    }

    [Fact]
    public async Task UserTextWithoutExplicitFormatRemainsPlainText()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();

        server.SetMessages(session.SessionId, [server.CreateUserMessage("msg_user", "# Literal user input")]);
        server.PushEvent("message.updated", new
        {
            sessionID = session.SessionId,
        });

        await WaitUntilAsync(
            () => session.Messages.Any(message =>
                message.Parts.OfType<OpenCodeTextMessagePart>().Any(part =>
                    part.Text == "# Literal user input" && part.Format == OpenCodeTextFormat.PlainText)),
            TimeSpan.FromSeconds(3));
    }

    [Fact]
    public async Task MessagePartEventsRefreshActiveToolActivity()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();

        server.SetMessages(session.SessionId, [server.CreateToolMessage("msg_tool", "call-1", "bash", "running")]);
        server.PushEvent("message.part.updated", new
        {
            sessionID = session.SessionId,
            part = new
            {
                id = "msg_tool-part",
                sessionID = session.SessionId,
            },
        });

        await WaitUntilAsync(
            () => session.ToolActivities.Any(activity =>
                activity.ToolName == "bash" && activity.Status == OpenCodeToolStatus.Running),
            TimeSpan.FromSeconds(3));

        server.SetMessages(session.SessionId, [server.CreateToolMessage("msg_tool", "call-1", "bash", "completed")]);
        server.PushEvent("message.part.updated", new
        {
            sessionID = session.SessionId,
            part = new
            {
                id = "msg_tool-part",
                sessionID = session.SessionId,
            },
        });

        await WaitUntilAsync(
            () => session.ToolActivities.Any(activity =>
                activity.ToolName == "bash" && activity.Status == OpenCodeToolStatus.Completed),
            TimeSpan.FromSeconds(3));
    }

    [Fact]
    public async Task FullRefreshPreservesTokenDiagnosticsAfterLiveMessageUpdate()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var createdAt = DateTimeOffset.UtcNow;

        server.PushEvent("message.updated", new
        {
            sessionID = session.SessionId,
            info = new
            {
                id = "msg-token-refresh",
                sessionID = session.SessionId,
                role = "assistant",
                parentID = "msg-user",
                finish = "stop",
                agent = "assistant",
                time = new
                {
                    created = createdAt.ToUnixTimeMilliseconds(),
                },
                model = new
                {
                    providerID = "opencode",
                    modelID = "gpt-5-nano",
                },
            },
        });

        await WaitUntilAsync(
            () => session.Messages.Any(message => message.Id == "msg-token-refresh" && message.Diagnostics.Count == 1),
            TimeSpan.FromSeconds(3));

        server.SetMessages(session.SessionId,
        [
            new
            {
                info = new
                {
                    id = "msg-token-refresh",
                    role = "assistant",
                    parentID = "msg-user",
                    finish = "stop",
                    agent = "assistant",
                    time = new
                    {
                        created = createdAt.ToUnixTimeMilliseconds(),
                    },
                    model = new
                    {
                        providerID = "opencode",
                        modelID = "gpt-5-nano",
                    },
                },
                parts = new object[]
                {
                    new
                    {
                        id = "part-text",
                        type = "text",
                        text = "done",
                    },
                    new
                    {
                        id = "part-step-finish",
                        type = "step-finish",
                        tokens = new
                        {
                            input = 49152,
                        },
                    },
                },
            },
        ]);
        server.PushEvent("message.part.updated", new
        {
            sessionID = session.SessionId,
            part = new
            {
                id = "part-step-finish",
                sessionID = session.SessionId,
                messageID = "msg-token-refresh",
                type = "step-finish",
                tokens = new
                {
                    input = 49152,
                },
            },
        });

        await WaitUntilAsync(
            () => session.Messages.Any(message =>
                message.Id == "msg-token-refresh"
                && message.Diagnostics.Any(diagnostic => diagnostic.Key == "input" && diagnostic.Value == "49152")),
            TimeSpan.FromSeconds(3));
    }

    [Fact]
    public async Task MessagePartDeltasPopulateAssistantTextBeforeFullMessageRefresh()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var transcriptChangeCount = 0;
        session.Changed += (_, args) =>
        {
            if (args.HasChange(OpenCodeSessionChangeKind.Transcript))
            {
                Interlocked.Increment(ref transcriptChangeCount);
            }
        };
        server.PushEvent("message.updated", new
        {
            sessionID = session.SessionId,
            info = new
            {
                id = "msg_streaming",
                sessionID = session.SessionId,
                role = "assistant",
                agent = "assistant",
                time = new
                {
                    created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                },
                providerID = "opencode",
                modelID = "gpt-5-nano",
            },
        });
        server.PushEvent("message.part.updated", new
        {
            sessionID = session.SessionId,
            part = new
            {
                id = "part_streaming_text",
                sessionID = session.SessionId,
                messageID = "msg_streaming",
                type = "text",
                text = string.Empty,
            },
            time = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
        });
        server.PushEvent("message.part.delta", new
        {
            sessionID = session.SessionId,
            messageID = "msg_streaming",
            partID = "part_streaming_text",
            field = "text",
            delta = "Hello ",
        });
        server.PushEvent("message.part.delta", new
        {
            sessionID = session.SessionId,
            messageID = "msg_streaming",
            partID = "part_streaming_text",
            field = "text",
            delta = "streaming now",
        });

        await WaitUntilAsync(
            () => session.Messages.Any(message =>
                    message.Id == "msg_streaming"
                    && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "Hello streaming now"))
                && Volatile.Read(ref transcriptChangeCount) > 0,
            TimeSpan.FromSeconds(3));
    }

    [Fact]
    public async Task MessagePartUpdatesDoNotReplaceAccumulatedStreamingTextWithFragments()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var transcriptChangeCount = 0;
        session.Changed += (_, args) =>
        {
            if (args.HasChange(OpenCodeSessionChangeKind.Transcript))
            {
                Interlocked.Increment(ref transcriptChangeCount);
            }
        };
        var streamingTimeout = TimeSpan.FromSeconds(10);

        server.PushEvent("message.updated", new
        {
            sessionID = session.SessionId,
            info = new
            {
                id = "msg_streaming_fragment",
                sessionID = session.SessionId,
                role = "assistant",
                agent = "assistant",
                time = new
                {
                    created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                },
                providerID = "opencode",
                modelID = "gpt-5-nano",
            },
        });
        server.PushEvent("message.part.updated", new
        {
            sessionID = session.SessionId,
            part = new
            {
                id = "part_streaming_fragment_text",
                sessionID = session.SessionId,
                messageID = "msg_streaming_fragment",
                type = "text",
                text = string.Empty,
            },
        });
        server.PushEventWithoutTranscriptProjection("message.part.delta", new
        {
            sessionID = session.SessionId,
            messageID = "msg_streaming_fragment",
            partID = "part_streaming_fragment_text",
            field = "text",
            delta = "Hello streaming now",
        });

        await WaitUntilAsync(
            () => GetFirstTextPart(session, "msg_streaming_fragment") == "Hello streaming now",
            streamingTimeout);

        var changesBeforeStaleRefresh = Volatile.Read(ref transcriptChangeCount);
        server.SetMessages(session.SessionId, [CreateAssistantMessageWithTextPartId("msg_streaming_fragment", "Hello streaming now", "part_streaming_fragment_text")]);
        await InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.Transcript, CancellationToken.None);

        await WaitUntilAsync(
            () => Volatile.Read(ref transcriptChangeCount) > changesBeforeStaleRefresh,
            streamingTimeout);
        Assert.Equal("Hello streaming now", GetFirstTextPart(session, "msg_streaming_fragment"));

        var changesBeforeFragmentUpdate = Volatile.Read(ref transcriptChangeCount);
        server.PushEvent("message.part.updated", new
        {
            sessionID = session.SessionId,
            part = new
            {
                id = "part_streaming_fragment_text",
                sessionID = session.SessionId,
                messageID = "msg_streaming_fragment",
                type = "text",
                text = "Hello streaming now",
            },
        });

        await WaitUntilAsync(
            () => Volatile.Read(ref transcriptChangeCount) > changesBeforeFragmentUpdate,
            streamingTimeout);
        Assert.Equal("Hello streaming now", GetFirstTextPart(session, "msg_streaming_fragment"));

        server.SetMessages(session.SessionId, [CreateAssistantMessageWithTextPartId("msg_streaming_fragment", "Hello streaming now!", "part_streaming_fragment_text")]);
        await InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.Transcript, CancellationToken.None);

        await WaitUntilAsync(
            () => GetFirstTextPart(session, "msg_streaming_fragment") == "Hello streaming now!",
            streamingTimeout);
    }

    [Fact]
    public async Task AuthoritativeCompletedBoundaryReplacesLongerPendingLiveText()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        server.SetMessages(session.SessionId,
        [
            server.CreateUserMessage("msg_user", "prompt"),
            server.CreateAssistantMessage("msg_final", "provider proof reply", "msg_user", "stop"),
        ]);
        server.SetTurnsPayload(session.SessionId, new
        {
            turns = new[]
            {
                new
                {
                    id = "turn:msg_user",
                    startMessageID = "msg_user",
                    intermediateMessageIDs = Array.Empty<string>(),
                    compactionBoundaryMessageIDs = Array.Empty<string>(),
                    finalOutputMessageID = "msg_final",
                    status = "complete",
                },
            },
        });
        await InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.Transcript, CancellationToken.None);
        Assert.Equal("provider proof reply", GetFirstTextPart(session, "msg_final"));

        server.PushEventWithoutTranscriptProjection("message.part.delta", new
        {
            sessionID = session.SessionId,
            messageID = "msg_final",
            partID = "0",
            field = "text",
            delta = "provider proof reply",
        });
        await WaitUntilAsync(
            () => GetFirstTextPart(session, "msg_final") == "provider proof replyprovider proof reply",
            TimeSpan.FromSeconds(3));

        await InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.Transcript, CancellationToken.None);

        Assert.Equal("provider proof reply", GetFirstTextPart(session, "msg_final"));
        Assert.Equal(OpenCodeTranscriptWindowStatus.Complete, session.TranscriptWindow.Status);
        var boundary = Assert.Single(session.WorkBoundaries);
        Assert.Equal("msg_final", boundary.FinalOutputMessageId);
        Assert.True(boundary.IsComplete);
    }

    [Fact]
    public async Task FullRefreshDoesNotReplaceAccumulatedStreamingTextWithStaleSnapshot()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var transcriptChangeCount = 0;
        session.Changed += (_, args) =>
        {
            if (args.HasChange(OpenCodeSessionChangeKind.Transcript))
            {
                Interlocked.Increment(ref transcriptChangeCount);
            }
        };
        var accumulatedText = string.Join('\n', Enumerable.Range(1, 8).Select(index => $"streamed line {index}"));

        server.SetStatus(session.SessionId, new
        {
            type = "busy",
        });
        server.PushEvent("session.status", new
        {
            sessionID = session.SessionId,
            status = new
            {
                type = "busy",
            },
        });
        await WaitUntilAsync(() => session.State == OpenCodeSessionState.Running, TimeSpan.FromSeconds(3));

        server.PushEvent("message.updated", new
        {
            sessionID = session.SessionId,
            info = new
            {
                id = "msg_streaming_refresh",
                sessionID = session.SessionId,
                role = "assistant",
                agent = "assistant",
                time = new
                {
                    created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                },
                providerID = "opencode",
                modelID = "gpt-5-nano",
            },
        });
        server.PushEvent("message.part.updated", new
        {
            sessionID = session.SessionId,
            part = new
            {
                id = "part_streaming_refresh_text",
                sessionID = session.SessionId,
                messageID = "msg_streaming_refresh",
                type = "text",
                text = string.Empty,
            },
        });
        server.PushEvent("message.part.delta", new
        {
            sessionID = session.SessionId,
            messageID = "msg_streaming_refresh",
            partID = "part_streaming_refresh_text",
            field = "text",
            delta = accumulatedText,
        });

        await WaitUntilAsync(
            () => GetFirstTextPart(session, "msg_streaming_refresh") == accumulatedText,
            TimeSpan.FromSeconds(3));

        var changesBeforeStaleRefresh = Volatile.Read(ref transcriptChangeCount);
        server.SetMessages(session.SessionId, [server.CreateAssistantMessage("msg_streaming_refresh", "streamed line 1\nstreamed line 2")]);
        server.PushEvent("session.updated", new
        {
            sessionID = session.SessionId,
        });

        await WaitUntilAsync(
            () => Volatile.Read(ref transcriptChangeCount) > changesBeforeStaleRefresh,
            TimeSpan.FromSeconds(3));
        Assert.Equal(accumulatedText, GetFirstTextPart(session, "msg_streaming_refresh"));

        server.SetMessages(session.SessionId, [server.CreateAssistantMessage("msg_streaming_refresh", accumulatedText + "\nfinal line")]);
        server.PushEvent("session.updated", new
        {
            sessionID = session.SessionId,
        });

        await WaitUntilAsync(
            () => GetFirstTextPart(session, "msg_streaming_refresh") == accumulatedText + "\nfinal line",
            TimeSpan.FromSeconds(3));
    }

    [Fact]
    public async Task ReadyRefreshDoesNotDropStreamedFinalAnswerWhenSnapshotStillShowsOnlyToolWork()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-user", "Use the tool and summarize the result"),
            server.CreateAssistantMessage("msg-tool-plan", "I'll run a safe workspace command.", "msg-user", "tool-calls"),
            server.CreateToolMessage("msg-tool-result", "call-tool", "bash", "completed"),
        ]);
        await using var session = await server.CreateSessionAsync();
        var transcriptChangeCount = 0;
        session.Changed += (_, args) =>
        {
            if (args.HasChange(OpenCodeSessionChangeKind.Transcript))
            {
                Interlocked.Increment(ref transcriptChangeCount);
            }
        };

        await WaitUntilAsync(() => session.State == OpenCodeSessionState.Running, TimeSpan.FromSeconds(3));

        server.PushEvent("message.updated", new
        {
            sessionID = session.SessionId,
            info = new
            {
                id = "msg-final-streamed",
                sessionID = session.SessionId,
                role = "assistant",
                parentID = "msg-user",
                finish = "stop",
                agent = "assistant",
                time = new
                {
                    created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                },
                providerID = "opencode",
                modelID = "gpt-5-nano",
            },
        });
        server.PushEvent("message.part.updated", new
        {
            sessionID = session.SessionId,
            part = new
            {
                id = "part-final-streamed-text",
                sessionID = session.SessionId,
                messageID = "msg-final-streamed",
                type = "text",
                text = string.Empty,
            },
        });
        server.PushEvent("message.part.delta", new
        {
            sessionID = session.SessionId,
            messageID = "msg-final-streamed",
            partID = "part-final-streamed-text",
            field = "text",
            delta = "Final answer after the tool result.",
        });

        await WaitUntilAsync(
            () => GetFirstTextPart(session, "msg-final-streamed") == "Final answer after the tool result.",
            TimeSpan.FromSeconds(3));

        var changesBeforeReadyStaleRefresh = Volatile.Read(ref transcriptChangeCount);
        server.SetStatus(session.SessionId, new { type = "idle" });
        server.PushEvent("session.status", new
        {
            sessionID = session.SessionId,
            status = new { type = "idle" },
        });

        await WaitUntilAsync(
            () => Volatile.Read(ref transcriptChangeCount) > changesBeforeReadyStaleRefresh,
            TimeSpan.FromSeconds(3));
        Assert.Equal("Final answer after the tool result.", GetFirstTextPart(session, "msg-final-streamed"));
        Assert.Single(session.Messages.Where(message => message.Id == "msg-tool-result"));
    }

    [Fact]
    public async Task ToolPartsPreserveInputAndStructuredDetails()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();

        server.SetMessages(session.SessionId,
        [
            new
            {
                info = new
                {
                    id = "msg_tool_detail",
                    role = "assistant",
                    agent = "assistant",
                    time = new
                    {
                        created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                    },
                },
                parts = new object[]
                {
                    new
                    {
                        type = "tool",
                        callID = "call-detail",
                        tool = "bash",
                        input = new
                        {
                            command = "git status --short",
                        },
                        state = new
                        {
                            status = "completed",
                            title = "Inspect working tree",
                            output = "clean",
                            metadata = new
                            {
                                exitCode = 0,
                            },
                        },
                    },
                },
            },
        ]);

        server.PushEvent("message.updated", new
        {
            sessionID = session.SessionId,
            info = new
            {
                id = "msg_tool_detail",
                sessionID = session.SessionId,
            },
        });

        await WaitUntilAsync(
            () => session.Messages.Any(message =>
                message.Parts.OfType<OpenCodeToolMessagePart>().Any(part => part.CallId == "call-detail")),
            TimeSpan.FromSeconds(3));

        var tool = session.Messages
            .SelectMany(message => message.Parts.OfType<OpenCodeToolMessagePart>())
            .Single(part => part.CallId == "call-detail");

        Assert.Contains("git status --short", tool.Input ?? string.Empty);
        Assert.Equal("clean", tool.Summary);
        Assert.True(tool.Details.TryGetValue("metadata", out var metadata));
        Assert.Contains("exitCode", metadata);
    }

    [Fact]
    public async Task SessionStatusEventsUsePropertiesStatus()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();

        server.PushEvent("session.status", new
        {
            sessionID = "ses_other",
            status = new
            {
                type = "busy",
            },
        });

        await Task.Delay(300);
        Assert.Equal(OpenCodeSessionState.Ready, session.State);
        Assert.Equal("Ready", session.StatusText);

        server.SetStatus(session.SessionId, new
        {
            type = "retry",
            attempt = 2,
            message = "warming provider",
            next = 123,
        });
        server.PushEvent("session.status", new
        {
            sessionID = session.SessionId,
            status = new
            {
                type = "retry",
                attempt = 2,
                message = "warming provider",
                next = 123,
            },
        });

        await WaitUntilAsync(
            () => session.State == OpenCodeSessionState.Running
                && session.StatusText == "Retrying (attempt 2): warming provider",
            TimeSpan.FromSeconds(3));
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "RuntimePolling")]
    public async Task UnexpectedEventStreamFailureDegradesWithoutFaulting()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var errorCount = 0;
        session.Changed += (_, args) =>
        {
            if (args.Kind == OpenCodeSessionChangeKind.Error)
            {
                Interlocked.Increment(ref errorCount);
            }
        };

        await session.SubmitAsync("Reply with READY.");
        await WaitUntilAsync(() => session.State == OpenCodeSessionState.Running, TimeSpan.FromSeconds(3));

        server.CloseEventStreams();

        await server.WaitForEventConnectionsAsync(2, TimeSpan.FromSeconds(3));
        await Task.Delay(300);

        Assert.Equal(0, errorCount);
        Assert.Null(session.LastError);
        Assert.NotEqual(OpenCodeSessionState.Faulted, session.State);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "RuntimeLifecycle")]
    public async Task ActiveRunsSettleFromReconnectBaseline()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();

        await session.SubmitAsync("Reply with READY.");
        await WaitUntilAsync(() => session.State == OpenCodeSessionState.Running, TimeSpan.FromSeconds(3));
        Assert.NotNull(server.LastPromptBodyJson);
        using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
        var promptMessageId = prompt.RootElement.GetProperty("messageID").GetString();
        Assert.False(string.IsNullOrWhiteSpace(promptMessageId));

        server.SetMessages(session.SessionId,
        [
            server.CreateUserMessage(promptMessageId!, "Reply with READY."),
            server.CreateAssistantMessage("msg_ready", "READY", promptMessageId, "stop"),
        ]);
        server.SetStatus(session.SessionId, new
        {
            type = "idle",
        });
        server.CloseEventStreams();
        await server.WaitForEventConnectionsAsync(2, TimeSpan.FromSeconds(3));

        await WaitUntilAsync(
            () => session.State == OpenCodeSessionState.Ready
                && session.Messages.Any(message =>
                    message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "READY")),
            TimeSpan.FromSeconds(4));
    }

    [Fact]
    public async Task ProviderCapabilitiesUseConnectedProvidersAndDefaults()
    {
        using var server = new FakeOpenCodeServer();
        server.SetProviderPayload(new
        {
            connected = new[] { "anthropic" },
            @default = new Dictionary<string, string>
            {
                ["anthropic"] = "claude-opus",
                ["openai"] = "gpt-5",
            },
            all = new object[]
            {
                new
                {
                    id = "anthropic",
                    name = "Anthropic",
                    models = new Dictionary<string, object>
                    {
                        ["claude-opus"] = new
                        {
                            id = "claude-opus",
                            providerID = "anthropic",
                            name = "Claude Opus",
                            limit = new { context = 200000 },
                            capabilities = new { reasoning = true, toolcall = true },
                            variants = new Dictionary<string, object> { ["thinking"] = new { } },
                        },
                        ["claude-old"] = new
                        {
                            id = "claude-old",
                            providerID = "anthropic",
                            name = "Claude Old",
                            status = "deprecated",
                            capabilities = new { reasoning = false, toolcall = true },
                        },
                    },
                },
                new
                {
                    id = "openai",
                    name = "OpenAI",
                    models = new Dictionary<string, object>
                    {
                        ["gpt-5"] = new
                        {
                            id = "gpt-5",
                            providerID = "openai",
                            name = "GPT-5",
                            capabilities = new { reasoning = true, toolcall = true },
                        },
                    },
                },
            },
        });

        await using var session = await server.CreateSessionAsync();

        var model = Assert.Single(session.Capabilities.AvailableModels);
        Assert.Equal("anthropic", model.ProviderId);
        Assert.Equal("Anthropic", model.ProviderName);
        Assert.Equal(200000, model.ContextWindowTokens);
        Assert.Equal("claude-opus", model.ModelId);
        Assert.Equal(new OpenCodeModelSelection("anthropic", "claude-opus"), session.Capabilities.CurrentModel);
        Assert.Equal(new[] { "thinking" }, session.Capabilities.AvailableVariants);
        Assert.DoesNotContain(session.Capabilities.AvailableModels, option => option.ModelId == "claude-old");
        Assert.DoesNotContain(session.Capabilities.AvailableModels, option => option.ProviderId == "openai");
    }

    [Fact]
    public async Task ProviderBootstrapIgnoresRawAuthAndConfigAdjacentFields()
    {
        const string apiKeySentinel = "SECRET_PROVIDER_ROUTE_API_KEY";
        const string authTokenSentinel = "SECRET_PROVIDER_ROUTE_AUTH_TOKEN";
        const string refreshSentinel = "SECRET_PROVIDER_ROUTE_REFRESH_TOKEN";
        const string baseUrlSentinel = "https://provider-secret.example.invalid";
        const string accountSentinel = "SECRET_PROVIDER_ROUTE_ACCOUNT_ID";
        const string organizationSentinel = "SECRET_PROVIDER_ROUTE_ORG_ID";
        using var server = new FakeOpenCodeServer();
        server.SetProviderPayload(new
        {
            connected = new[] { "openai" },
            @default = new Dictionary<string, string> { ["openai"] = "gpt-5.5" },
            all = new object[]
            {
                new
                {
                    id = "openai",
                    name = "OpenAI",
                    apiKey = apiKeySentinel,
                    auth = new { token = authTokenSentinel, refreshToken = refreshSentinel },
                    options = new { baseURL = baseUrlSentinel, headers = new { Authorization = "Bearer " + authTokenSentinel } },
                    account = new { id = accountSentinel, org = organizationSentinel },
                    models = new Dictionary<string, object>
                    {
                        ["gpt-5.5"] = new
                        {
                            id = "gpt-5.5",
                            providerID = "openai",
                            name = "GPT-5.5",
                            baseURL = baseUrlSentinel,
                            headers = new { Authorization = "Bearer " + authTokenSentinel },
                            capabilities = new { reasoning = true },
                        },
                    },
                },
            },
        });

        await using var session = await server.CreateSessionAsync();

        var model = Assert.Single(session.Capabilities.AvailableModels);
        Assert.Equal("openai", model.ProviderId);
        Assert.Equal("OpenAI", model.ProviderName);
        Assert.Equal("gpt-5.5", model.ModelId);

        var snapshot = await ((IOpenCodeSnapshotSession)session).ExportSnapshotAsync();
        var snapshotJson = JsonSerializer.Serialize(snapshot);

        Assert.DoesNotContain(apiKeySentinel, snapshotJson, StringComparison.Ordinal);
        Assert.DoesNotContain(authTokenSentinel, snapshotJson, StringComparison.Ordinal);
        Assert.DoesNotContain(refreshSentinel, snapshotJson, StringComparison.Ordinal);
        Assert.DoesNotContain(baseUrlSentinel, snapshotJson, StringComparison.Ordinal);
        Assert.DoesNotContain(accountSentinel, snapshotJson, StringComparison.Ordinal);
        Assert.DoesNotContain(organizationSentinel, snapshotJson, StringComparison.Ordinal);
        Assert.DoesNotContain(server.RequestPaths, path => path.StartsWith("/provider/auth", StringComparison.Ordinal));
        Assert.DoesNotContain(server.RequestPaths, path => path.StartsWith("/config", StringComparison.Ordinal));
    }

    [Fact]
    public async Task PreferredLowVariantSurvivesModelReapplicationAndPromptSubmission()
    {
        using var server = new FakeOpenCodeServer();
        server.SetProviderPayload(new
        {
            connected = new[] { "openai" },
            @default = new Dictionary<string, string> { ["openai"] = "gpt-5.5" },
            all = new object[]
            {
                new
                {
                    id = "openai",
                    name = "OpenAI",
                    models = new Dictionary<string, object>
                    {
                        ["gpt-5.5"] = new
                        {
                            id = "gpt-5.5",
                            providerID = "openai",
                            name = "GPT-5.5",
                            capabilities = new { reasoning = true, toolcall = true },
                            variants = new Dictionary<string, object> { ["low"] = new { }, ["high"] = new { } },
                        },
                    },
                },
            },
        });

        await using var session = await server.CreateSessionAsync(preferredModel: new OpenCodeModelSelection("openai", "gpt-5.5", "low"));

        Assert.Equal("low", session.Capabilities.CurrentVariant);
        Assert.Equal(new OpenCodeModelSelection("openai", "gpt-5.5", "low"), session.Capabilities.CurrentModel);

        await session.SetModelAsync(new OpenCodeModelSelection("openai", "gpt-5.5"));

        Assert.Equal("low", session.Capabilities.CurrentVariant);
        Assert.Equal(new OpenCodeModelSelection("openai", "gpt-5.5", "low"), session.Capabilities.CurrentModel);

        await session.SubmitAsync("Use the default tier.");

        Assert.NotNull(server.LastPromptBodyJson);
        using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
        Assert.Equal("openai", prompt.RootElement.GetProperty("model").GetProperty("providerID").GetString());
        Assert.Equal("gpt-5.5", prompt.RootElement.GetProperty("model").GetProperty("modelID").GetString());
        Assert.Equal("low", prompt.RootElement.GetProperty("variant").GetString());
    }

    [Fact]
    public async Task ExactSessionRestoreHydratesCurrentModelFromLatestValidMessageMetadata()
    {
        using var server = new FakeOpenCodeServer();
        server.SetProviderPayload(CreateOpenAiRunTargetProviderPayload());
        server.SetMessages(server.SessionId,
        [
            CreateAssistantMessageWithRunTarget("msg-restored", "plan", "openai", "gpt-5.5", "low"),
        ]);

        await using var session = await server.CreateSessionAsync(existingSessionId: server.SessionId, createSessionOnStart: false);

        Assert.Equal(new OpenCodeModelSelection("openai", "gpt-5.5", "low"), session.Capabilities.CurrentModel);
        Assert.Equal("low", session.Capabilities.CurrentVariant);
        Assert.Equal("plan", session.Capabilities.CurrentAgent);

        await session.SubmitAsync("continue restored target");

        Assert.NotNull(server.LastPromptBodyJson);
        using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
        Assert.Equal("openai", prompt.RootElement.GetProperty("model").GetProperty("providerID").GetString());
        Assert.Equal("gpt-5.5", prompt.RootElement.GetProperty("model").GetProperty("modelID").GetString());
        Assert.Equal("low", prompt.RootElement.GetProperty("variant").GetString());
        Assert.Equal("plan", prompt.RootElement.GetProperty("agent").GetString());
    }

    [Fact]
    public async Task ExactSessionRestoreUsesEarlierValidModelWhenLaterMetadataHasStaleVariant()
    {
        using var server = new FakeOpenCodeServer();
        server.SetProviderPayload(CreateOpenAiRunTargetProviderPayload());
        server.SetMessages(server.SessionId,
        [
            CreateAssistantMessageWithRunTarget("msg-valid-target", "plan", "openai", "gpt-5.5", "low"),
            CreateAssistantMessageWithRunTarget("msg-stale-variant", "plan", "openai", "gpt-5.5", "retired"),
        ]);

        await using var session = await server.CreateSessionAsync(existingSessionId: server.SessionId, createSessionOnStart: false);

        Assert.Equal(new OpenCodeModelSelection("openai", "gpt-5.5", "low"), session.Capabilities.CurrentModel);
        Assert.Equal("low", session.Capabilities.CurrentVariant);

        await session.SubmitAsync("continue earlier valid model target");

        Assert.NotNull(server.LastPromptBodyJson);
        using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
        Assert.Equal("openai", prompt.RootElement.GetProperty("model").GetProperty("providerID").GetString());
        Assert.Equal("gpt-5.5", prompt.RootElement.GetProperty("model").GetProperty("modelID").GetString());
        Assert.Equal("low", prompt.RootElement.GetProperty("variant").GetString());
        Assert.DoesNotContain("retired", server.LastPromptBodyJson!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SnapshotRoundTripUsesEarlierValidModelWhenLaterMetadataHasStaleVariant()
    {
        using var exportServer = new FakeOpenCodeServer();
        exportServer.SetProviderPayload(CreateOpenAiRunTargetProviderPayload());
        exportServer.SetMessages(exportServer.SessionId,
        [
            CreateAssistantMessageWithRunTarget("msg-valid-target", "plan", "openai", "gpt-5.5", "low"),
            CreateAssistantMessageWithRunTarget("msg-stale-variant", "plan", "openai", "gpt-5.5", "retired"),
        ]);
        await using var exportSession = await exportServer.CreateSessionAsync(existingSessionId: exportServer.SessionId, createSessionOnStart: false);

        var snapshot = await ((IOpenCodeSnapshotSession)exportSession).ExportSnapshotAsync();

        Assert.Null(snapshot.PreferredModel);
        Assert.Null(snapshot.PreferredVariant);

        using var importServer = new FakeOpenCodeServer();
        importServer.SetProviderPayload(CreateOpenAiRunTargetProviderPayload());
        importServer.SetMessages(snapshot.SessionId,
        [
            CreateAssistantMessageWithRunTarget("msg-valid-target", "plan", "openai", "gpt-5.5", "low"),
            CreateAssistantMessageWithRunTarget("msg-stale-variant", "plan", "openai", "gpt-5.5", "retired"),
        ]);
        importServer.SetStatus(snapshot.SessionId, new { type = "idle" });
        importServer.SetTurnsPayload(snapshot.SessionId, new { turns = Array.Empty<object>() });
        await using var importSession = await importServer.CreateSessionAsync(createSessionOnStart: false);

        await ((IOpenCodeSnapshotSession)importSession).ImportSnapshotAsync(snapshot);

        Assert.Equal(new OpenCodeModelSelection("openai", "gpt-5.5", "low"), importSession.Capabilities.CurrentModel);
        Assert.Equal("low", importSession.Capabilities.CurrentVariant);

        await importSession.SubmitAsync("continue earlier valid snapshot target");

        Assert.NotNull(importServer.LastPromptBodyJson);
        using var prompt = JsonDocument.Parse(importServer.LastPromptBodyJson!);
        Assert.Equal("openai", prompt.RootElement.GetProperty("model").GetProperty("providerID").GetString());
        Assert.Equal("gpt-5.5", prompt.RootElement.GetProperty("model").GetProperty("modelID").GetString());
        Assert.Equal("low", prompt.RootElement.GetProperty("variant").GetString());
        Assert.DoesNotContain("retired", importServer.LastPromptBodyJson!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ExactSessionRestoreUsesEarlierValidAgentWhenLaterMetadataHasStaleAgent()
    {
        using var server = new FakeOpenCodeServer();
        server.SetProviderPayload(CreateOpenAiRunTargetProviderPayload());
        server.SetMessages(server.SessionId,
        [
            CreateAssistantMessageWithRunTarget("msg-valid-agent", "plan", "openai", "gpt-5.5", "low"),
            CreateAssistantMessageWithRunTarget("msg-stale-agent", "missing-agent", "openai", "gpt-5.5", "low"),
        ]);

        await using var session = await server.CreateSessionAsync(existingSessionId: server.SessionId, createSessionOnStart: false);

        Assert.Equal("plan", session.Capabilities.CurrentAgent);

        await session.SubmitAsync("continue earlier valid agent target");

        Assert.NotNull(server.LastPromptBodyJson);
        using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
        Assert.Equal("plan", prompt.RootElement.GetProperty("agent").GetString());
        Assert.DoesNotContain("missing-agent", server.LastPromptBodyJson!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ExplicitPreferredModelWinsOverExactSessionMessageMetadata()
    {
        using var server = new FakeOpenCodeServer();
        server.SetProviderPayload(CreateOpenAiRunTargetProviderPayload());
        server.SetMessages(server.SessionId,
        [
            CreateAssistantMessageWithRunTarget("msg-restored", "plan", "openai", "gpt-5.5", "low"),
        ]);

        await using var session = await server.CreateSessionAsync(
            preferredModel: new OpenCodeModelSelection("openai", "gpt-5.5-pro", "high"),
            existingSessionId: server.SessionId,
            createSessionOnStart: false);

        Assert.Equal(new OpenCodeModelSelection("openai", "gpt-5.5-pro", "high"), session.Capabilities.CurrentModel);
        Assert.Equal("high", session.Capabilities.CurrentVariant);

        await session.SubmitAsync("continue preferred target");

        Assert.NotNull(server.LastPromptBodyJson);
        using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
        Assert.Equal("openai", prompt.RootElement.GetProperty("model").GetProperty("providerID").GetString());
        Assert.Equal("gpt-5.5-pro", prompt.RootElement.GetProperty("model").GetProperty("modelID").GetString());
        Assert.Equal("high", prompt.RootElement.GetProperty("variant").GetString());
    }

    [Fact]
    public async Task StaleExactSessionMessageMetadataFallsBackToAvailableDefaultTarget()
    {
        using var server = new FakeOpenCodeServer();
        server.SetProviderPayload(CreateOpenAiRunTargetProviderPayload());
        server.SetMessages(server.SessionId,
        [
            CreateAssistantMessageWithRunTarget("msg-restored", "missing-agent", "stale-provider", "stale-model", "stale-variant"),
        ]);

        await using var session = await server.CreateSessionAsync(existingSessionId: server.SessionId, createSessionOnStart: false);

        Assert.Equal(new OpenCodeModelSelection("openai", "gpt-5.5-pro"), session.Capabilities.CurrentModel);
        Assert.Null(session.Capabilities.CurrentVariant);
        Assert.Equal("build", session.Capabilities.CurrentAgent);

        await session.SubmitAsync("continue fallback target");

        Assert.NotNull(server.LastPromptBodyJson);
        using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
        Assert.Equal("openai", prompt.RootElement.GetProperty("model").GetProperty("providerID").GetString());
        Assert.Equal("gpt-5.5-pro", prompt.RootElement.GetProperty("model").GetProperty("modelID").GetString());
        Assert.False(prompt.RootElement.TryGetProperty("variant", out _));
        Assert.DoesNotContain("stale", server.LastPromptBodyJson!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SetVariantAlignsCurrentModelAndPromptSubmission()
    {
        using var server = new FakeOpenCodeServer();
        server.SetProviderPayload(new
        {
            connected = new[] { "openai" },
            @default = new Dictionary<string, string> { ["openai"] = "gpt-5.5" },
            all = new object[]
            {
                new
                {
                    id = "openai",
                    name = "OpenAI",
                    models = new Dictionary<string, object>
                    {
                        ["gpt-5.5"] = new
                        {
                            id = "gpt-5.5",
                            providerID = "openai",
                            name = "GPT-5.5",
                            capabilities = new { reasoning = true, toolcall = true },
                            variants = new Dictionary<string, object> { ["low"] = new { }, ["high"] = new { } },
                        },
                    },
                },
            },
        });

        await using var session = await server.CreateSessionAsync(preferredModel: new OpenCodeModelSelection("openai", "gpt-5.5"));

        await session.SetVariantAsync("low");

        Assert.Equal("low", session.Capabilities.CurrentVariant);
        Assert.Equal(new OpenCodeModelSelection("openai", "gpt-5.5", "low"), session.Capabilities.CurrentModel);

        await session.SubmitAsync("Use the selected tier.");

        Assert.NotNull(server.LastPromptBodyJson);
        using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
        Assert.Equal("openai", prompt.RootElement.GetProperty("model").GetProperty("providerID").GetString());
        Assert.Equal("gpt-5.5", prompt.RootElement.GetProperty("model").GetProperty("modelID").GetString());
        Assert.Equal("low", prompt.RootElement.GetProperty("variant").GetString());
    }

    [Fact]
    public async Task UnavailablePreferredModelFallsBackBeforePromptSubmission()
    {
        using var server = new FakeOpenCodeServer();
        server.SetProviderPayload(new
        {
            connected = new[] { "openai" },
            @default = new Dictionary<string, string> { ["openai"] = "gpt-5-codex" },
            all = new object[]
            {
                new
                {
                    id = "openai",
                    name = "OpenAI",
                    models = new Dictionary<string, object>
                    {
                        ["gpt-5-codex"] = new
                        {
                            id = "gpt-5-codex",
                            providerID = "openai",
                            name = "GPT-5 Codex",
                            capabilities = new { reasoning = true, toolcall = true },
                        },
                    },
                },
            },
        });

        await using var session = await server.CreateSessionAsync(preferredModel: new OpenCodeModelSelection("openai", "gpt-5.5", "low"));

        Assert.Equal(new OpenCodeModelSelection("openai", "gpt-5-codex"), session.Capabilities.CurrentModel);
        Assert.Null(session.Capabilities.CurrentVariant);

        await session.SubmitAsync("Use the available target.");

        Assert.NotNull(server.LastPromptBodyJson);
        using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
        Assert.Equal("openai", prompt.RootElement.GetProperty("model").GetProperty("providerID").GetString());
        Assert.Equal("gpt-5-codex", prompt.RootElement.GetProperty("model").GetProperty("modelID").GetString());
        Assert.False(prompt.RootElement.TryGetProperty("variant", out _));
    }

    [Fact]
    public async Task ImportedSnapshotPreferredModelIsNotExecutableWhenCurrentBootstrapHasNoModels()
    {
        using var server = new FakeOpenCodeServer();
        var staleSelection = new OpenCodeModelSelection("stale", "stale-model", "stale-variant");
        var snapshot = CreateReadySnapshot(OpenCodeSessionCapabilities.Empty) with
        {
            PreferredModel = staleSelection,
            PreferredVariant = "stale-variant",
        };
        server.SetMessages(snapshot.SessionId, []);
        server.SetStatus(snapshot.SessionId, new { type = "idle" });
        server.SetTurnsPayload(snapshot.SessionId, new { turns = Array.Empty<object>() });
        await using var session = await server.CreateSessionAsync(createSessionOnStart: false);

        await session.ImportSnapshotAsync(snapshot);

        Assert.Empty(session.Capabilities.AvailableModels);
        Assert.Null(session.Capabilities.CurrentModel);
        Assert.Null(session.Capabilities.CurrentVariant);

        await session.SubmitAsync("continue without stale model");

        Assert.NotNull(server.LastPromptBodyJson);
        using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
        Assert.False(prompt.RootElement.TryGetProperty("model", out _));
        Assert.False(prompt.RootElement.TryGetProperty("variant", out _));
    }

    [Fact]
    public async Task StructuredPromptSubmissionPostsTextAndFileParts()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var attachment = new OpenCodePromptAttachment("data:image/png;base64,AAA", "image/png", "clipboard.png");

        await ((IOpenCodePromptSubmissionSession)session).SubmitAsync(new OpenCodePromptSubmission("Describe this image", [attachment]));

        Assert.NotNull(server.LastPromptBodyJson);
        using var document = JsonDocument.Parse(server.LastPromptBodyJson!);
        var parts = document.RootElement.GetProperty("parts").EnumerateArray().ToArray();

        Assert.Equal(2, parts.Length);
        Assert.Equal("text", parts[0].GetProperty("type").GetString());
        Assert.Equal("Describe this image", parts[0].GetProperty("text").GetString());
        Assert.Equal("file", parts[1].GetProperty("type").GetString());
        Assert.Equal("image/png", parts[1].GetProperty("mime").GetString());
        Assert.Equal("clipboard.png", parts[1].GetProperty("filename").GetString());
        Assert.Equal("data:image/png;base64,AAA", parts[1].GetProperty("url").GetString());
    }

    [Fact]
    public async Task StructuredPromptPartsArePostedInOrder()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();

        await ((IOpenCodePromptSubmissionSession)session).SubmitAsync(new OpenCodePromptSubmission(string.Empty, Array.Empty<OpenCodePromptAttachment>())
        {
            Parts = new OpenCodePromptPart[]
            {
                new OpenCodePromptTextPart("Review "),
                new OpenCodePromptFilePart("file:///repo/src/App.cs", "text/plain", "App.cs")
                {
                    SourceText = "@src/App.cs",
                    SourcePath = "/repo/src/App.cs",
                },
                new OpenCodePromptAgentMentionPart("explore", "@explore", 8, 16),
            },
        });

        Assert.NotNull(server.LastPromptBodyJson);
        using var document = JsonDocument.Parse(server.LastPromptBodyJson!);
        var parts = document.RootElement.GetProperty("parts").EnumerateArray().ToArray();

        Assert.Equal(3, parts.Length);
        Assert.Equal("text", parts[0].GetProperty("type").GetString());
        Assert.Equal("Review ", parts[0].GetProperty("text").GetString());
        Assert.Equal("file", parts[1].GetProperty("type").GetString());
        Assert.Equal("file:///repo/src/App.cs", parts[1].GetProperty("url").GetString());
        Assert.Equal("/repo/src/App.cs", parts[1].GetProperty("source").GetProperty("path").GetString());
        Assert.Equal("agent", parts[2].GetProperty("type").GetString());
        Assert.Equal("explore", parts[2].GetProperty("name").GetString());
        Assert.Equal("@explore", parts[2].GetProperty("source").GetProperty("value").GetString());
    }

    [Fact]
    public async Task RuntimeLoadsAgentsAndCommandsIntoCapabilities()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();

        Assert.True(session.Capabilities.SupportsAgentSelection);
        Assert.True(session.Capabilities.SupportsAgentMentions);
        Assert.True(session.Capabilities.SupportsSlashCommands);
        Assert.True(session.Capabilities.SupportsShellCommands);
        Assert.Contains(session.Capabilities.AvailableAgents, agent => agent.Name == "build" && agent.Mode == OpenCodeAgentMode.Primary);
        Assert.Contains(session.Capabilities.AvailableAgents, agent => agent.Name == "explore" && agent.IsMentionable);
        Assert.Contains(session.Capabilities.AvailableCommands, command => command.Name == "review" && command.RunsAsSubtask == true);
    }

    [Fact]
    public async Task BootstrapAcceptsProducerValidLongDescriptionsAndLargeIgnoredArrays()
    {
        using var server = new FakeOpenCodeServer();
        server.SetAgentsPayload(new object[]
        {
            new { name = "build", description = new string('a', 513), mode = "primary", native = true },
        });
        server.SetCommandsPayload(new object[]
        {
            new
            {
                name = "review",
                description = new string('c', 513),
                source = "command",
                hints = Enumerable.Range(0, 4_097).Select(static index => index.ToString()).ToArray(),
            },
        });

        await using var session = await server.CreateSessionAsync(createSessionOnStart: false);

        Assert.Equal(new string('a', 513), Assert.Single(session.Capabilities.AvailableAgents).Description);
        Assert.Equal(new string('c', 513), Assert.Single(session.Capabilities.AvailableCommands).Description);
    }

    [Fact]
    public async Task CommandListRoute404DisablesSlashCommandsAndCommandExecutionFailsClosed()
    {
        using var server = new FakeOpenCodeServer();
        server.DisableCommandListRoute();
        await using var session = await server.CreateSessionAsync(createSessionOnStart: false);

        Assert.False(session.Capabilities.SupportsSlashCommands);
        Assert.Empty(session.Capabilities.AvailableCommands);

        await Assert.ThrowsAsync<NotSupportedException>(() =>
            ((IOpenCodeCommandSession)session).ExecuteCommandAsync(new OpenCodeCommandInvocation("review", "branch")));
        Assert.Null(server.LastCommandBodyJson);
        Assert.Equal(0, server.CreateSessionRequestCount);
    }

    [Fact]
    public async Task BootstrapRoutesPublishSupportedProviderAgentAndCommandFactsCoherently()
    {
        using var server = new FakeOpenCodeServer();
        server.SetProviderPayload(new
        {
            connected = new[] { "openai" },
            @default = new Dictionary<string, string> { ["openai"] = "gpt-5.5" },
            all = new object[]
            {
                new
                {
                    id = "openai",
                    name = "OpenAI",
                    models = new Dictionary<string, object>
                    {
                        ["gpt-5.5"] = new
                        {
                            id = "gpt-5.5",
                            providerID = "openai",
                            name = "GPT-5.5",
                            capabilities = new { reasoning = true },
                            variants = new Dictionary<string, object> { ["low"] = new { } },
                        },
                    },
                },
            },
        });
        await using var session = await server.CreateSessionAsync(createSessionOnStart: false);

        Assert.Equal(OpenCodeRuntimeRouteSupport.Supported, session.RuntimeBootstrapFacts.ProviderRouteState);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Supported, session.RuntimeBootstrapFacts.AgentRouteState);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Supported, session.RuntimeBootstrapFacts.CommandRouteState);
        Assert.Equal(new OpenCodeModelSelection("openai", "gpt-5.5"), session.Capabilities.CurrentModel);
        Assert.Equal(["low"], session.Capabilities.AvailableVariants);
        Assert.True(session.Capabilities.SupportsAgentSelection);
        Assert.True(session.Capabilities.SupportsSlashCommands);
    }

    [Fact]
    public async Task BootstrapRoute404ResponsesHideUnavailableProviderAgentAndCommandRows()
    {
        using var server = new FakeOpenCodeServer();
        server.DisableProviderRoute();
        server.DisableAgentRoute();
        server.DisableCommandListRoute();
        await using var session = await server.CreateSessionAsync(createSessionOnStart: false);

        Assert.Equal(OpenCodeRuntimeRouteSupport.Unsupported, session.RuntimeBootstrapFacts.ProviderRouteState);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Unsupported, session.RuntimeBootstrapFacts.AgentRouteState);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Unsupported, session.RuntimeBootstrapFacts.CommandRouteState);
        Assert.False(session.Capabilities.SupportsModelSelection);
        Assert.False(session.Capabilities.SupportsAgentSelection);
        Assert.False(session.Capabilities.SupportsAgentMentions);
        Assert.False(session.Capabilities.SupportsSlashCommands);
        Assert.Empty(session.Capabilities.AvailableModels);
        Assert.Empty(session.Capabilities.AvailableAgents);
        Assert.Empty(session.Capabilities.AvailableCommands);
    }

    [Fact]
    public async Task BootstrapMalformedAndTransientRouteFailuresRemainUnknownAndHidden()
    {
        using var server = new FakeOpenCodeServer();
        server.SetProviderRawJson("{");
        server.SetAgentsRawJson("{}");
        server.FailNextCommandRoute();
        await using var session = await server.CreateSessionAsync(createSessionOnStart: false);

        Assert.Equal(OpenCodeRuntimeRouteSupport.Unknown, session.RuntimeBootstrapFacts.ProviderRouteState);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Unknown, session.RuntimeBootstrapFacts.AgentRouteState);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Unknown, session.RuntimeBootstrapFacts.CommandRouteState);
        Assert.False(session.Capabilities.SupportsModelSelection);
        Assert.False(session.Capabilities.SupportsAgentSelection);
        Assert.False(session.Capabilities.SupportsSlashCommands);
        Assert.Empty(session.Capabilities.AvailableModels);
        Assert.Empty(session.Capabilities.AvailableAgents);
        Assert.Empty(session.Capabilities.AvailableCommands);
        Assert.Contains(session.ExportDiagnosticSnapshot(includeRawPayload: true).Events, entry => entry.Kind == "bootstrap" && entry.EventType == "provider" && entry.Action == "unknown");
        Assert.Contains(session.ExportDiagnosticSnapshot(includeRawPayload: true).Events, entry => entry.Kind == "bootstrap" && entry.EventType == "agent" && entry.Action == "unknown");
        Assert.Contains(session.ExportDiagnosticSnapshot(includeRawPayload: true).Events, entry => entry.Kind == "bootstrap" && entry.EventType == "command" && entry.Action == "unknown");
    }

    [Fact]
    public async Task RuntimeCommandExecutionRejectsUnknownAndDisabledCommandsBeforePosting()
    {
        using var server = new FakeOpenCodeServer();
        server.SetCommandsPayload(new object[]
        {
            new { name = "review", description = "review changes", source = "command", disabledReason = "Policy disabled" },
        });
        await using var session = await server.CreateSessionAsync(createSessionOnStart: false);

        await Assert.ThrowsAsync<NotSupportedException>(() =>
            ((IOpenCodeCommandSession)session).ExecuteCommandAsync(new OpenCodeCommandInvocation("missing", "branch")));
        Assert.Null(server.LastCommandBodyJson);
        Assert.Equal(0, server.CreateSessionRequestCount);

        var disabled = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ((IOpenCodeCommandSession)session).ExecuteCommandAsync(new OpenCodeCommandInvocation("review", "branch")));
        Assert.Contains("Policy disabled", disabled.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Null(server.LastCommandBodyJson);
        Assert.Equal(0, server.CreateSessionRequestCount);
    }

    [Fact]
    public async Task AgentCommandAndShellMethodsUseUpstreamRuntimeRoutes()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();

        await ((IOpenCodeAgentSession)session).SetAgentAsync("plan");
        await ((IOpenCodeCommandSession)session).ExecuteCommandAsync(new OpenCodeCommandInvocation("review", "branch")
        {
            Variant = "low",
        });
        await ((IOpenCodeShellCommandSession)session).ExecuteShellCommandAsync(new OpenCodeShellCommandInvocation("dotnet test"));

        Assert.NotNull(server.LastCommandBodyJson);
        using (var command = JsonDocument.Parse(server.LastCommandBodyJson!))
        {
            Assert.Equal("review", command.RootElement.GetProperty("command").GetString());
            Assert.Equal("branch", command.RootElement.GetProperty("arguments").GetString());
            Assert.Equal("plan", command.RootElement.GetProperty("agent").GetString());
            Assert.Equal("low", command.RootElement.GetProperty("variant").GetString());
        }

        Assert.NotNull(server.LastShellBodyJson);
        using var shell = JsonDocument.Parse(server.LastShellBodyJson!);
        Assert.Equal("dotnet test", shell.RootElement.GetProperty("command").GetString());
        Assert.Equal("plan", shell.RootElement.GetProperty("agent").GetString());
    }

    [Fact]
    public async Task ShellCommandFallsBackToSelectableAgentWhenCurrentAgentIsStale()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();

        await ((IOpenCodeAgentSession)session).SetAgentAsync("retired-agent");
        Assert.Equal("retired-agent", session.Capabilities.CurrentAgent);

        await ((IOpenCodeShellCommandSession)session).ExecuteShellCommandAsync(new OpenCodeShellCommandInvocation("dotnet test"));

        Assert.NotNull(server.LastShellBodyJson);
        using var shell = JsonDocument.Parse(server.LastShellBodyJson!);
        Assert.Equal("dotnet test", shell.RootElement.GetProperty("command").GetString());
        Assert.Equal("build", shell.RootElement.GetProperty("agent").GetString());
        Assert.DoesNotContain("retired-agent", server.LastShellBodyJson!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ShellCommandRejectsWhenNoSelectableAgentWithoutLeavingRunningState()
    {
        using var server = new FakeOpenCodeServer();
        server.SetAgentsPayload(new object[]
        {
            new { name = "explore", description = "Explore", mode = "subagent", native = true },
        });
        await using var session = await server.CreateSessionAsync();

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ((IOpenCodeShellCommandSession)session).ExecuteShellCommandAsync(new OpenCodeShellCommandInvocation("dotnet test")));

        Assert.Contains("available primary agent", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(OpenCodeSessionState.Ready, session.State);
        Assert.Null(server.LastShellBodyJson);
    }

    [Fact]
    public async Task RuntimeCommandFilePartsSerializeToCommandPartsPayload()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();

        await ((IOpenCodeCommandSession)session).ExecuteCommandAsync(new OpenCodeCommandInvocation("review", "branch")
        {
            FileParts =
            [
                new OpenCodePromptFilePart("file:///repo/src/App.cs", "text/plain", "App.cs")
                {
                    SourcePath = "/repo/src/App.cs",
                    SourceText = "@src/App.cs",
                },
                new OpenCodePromptFilePart("data:image/png;base64,AAA", "image/png", "clipboard.png"),
            ],
        });

        Assert.NotNull(server.LastCommandBodyJson);
        using var command = JsonDocument.Parse(server.LastCommandBodyJson!);
        var parts = command.RootElement.GetProperty("parts").EnumerateArray().ToArray();
        Assert.Equal(2, parts.Length);
        Assert.Equal("file", parts[0].GetProperty("type").GetString());
        Assert.Equal("file:///repo/src/App.cs", parts[0].GetProperty("url").GetString());
        Assert.Equal("/repo/src/App.cs", parts[0].GetProperty("source").GetProperty("path").GetString());
        Assert.Equal("data:image/png;base64,AAA", parts[1].GetProperty("url").GetString());
        Assert.Equal("clipboard.png", parts[1].GetProperty("filename").GetString());
    }

    [Fact]
    public async Task RuntimeAttachesExistingSessionWithoutCreatingNewSession()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync(existingSessionId: server.SessionId);

        Assert.Equal(server.SessionId, session.SessionId);
        Assert.Equal(0, server.CreateSessionRequestCount);
    }

    [Fact]
    public async Task ExistingSessionIdWinsOverLatestAutosaveRecovery()
    {
        var storageRoot = CreateTemporaryDirectory();

        try
        {
            using (var autosaveServer = new FakeOpenCodeServer())
            {
                await using var autosaveSession = await autosaveServer.CreateSessionAsync(
                    storageRoot: storageRoot,
                    persistenceOptions: CreateEnabledPersistenceOptions(4));

                autosaveServer.SetMessages(autosaveSession.SessionId, [autosaveServer.CreateAssistantMessage("msg_other", "OTHER AUTOSAVE")]);
                autosaveServer.PushEvent("message.updated", new { sessionID = autosaveSession.SessionId });

                await WaitUntilAsync(
                    () => autosaveSession.Messages.Any(message =>
                        message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "OTHER AUTOSAVE")),
                    TimeSpan.FromSeconds(3));
                await WaitUntilAsync(() => GetSnapshotFiles(storageRoot).Length > 0, TimeSpan.FromSeconds(3));
            }

            using var attachServer = new FakeOpenCodeServer();
            var targetSessionId = attachServer.SessionId;
            await using var attached = await attachServer.CreateSessionAsync(
                storageRoot: storageRoot,
                persistenceOptions: CreateEnabledPersistenceOptions(4),
                existingSessionId: targetSessionId);

            Assert.Equal(targetSessionId, attached.SessionId);
            Assert.Equal(0, attachServer.CreateSessionRequestCount);
            Assert.DoesNotContain(attached.Messages, message =>
                message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "OTHER AUTOSAVE"));
        }
        finally
        {
            Directory.Delete(storageRoot, recursive: true);
        }
    }

    [Fact]
    public async Task RuntimeListsAndGetsWorkspaceSessionCatalogThroughRoutes()
    {
        using var server = new FakeOpenCodeServer();
        var created = DateTimeOffset.Parse("2026-05-03T12:00:00Z");
        var updated = DateTimeOffset.Parse("2026-05-03T12:05:00Z");
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-catalog-routes");
        server.SetSessionCatalogPayload(new object[]
        {
            new
            {
                id = "ses-alpha",
                title = "Alpha task",
                description = "Inspect routing",
                agent = "build",
                model = new { id = "gpt-5.5", providerID = "openai", variant = "low" },
                directory = workspace,
                created = created.ToUnixTimeMilliseconds(),
                updated = updated.ToString("O"),
                share = new { url = "https://share.example/ses-alpha" },
            },
            new
            {
                id = "ses-beta",
                title = "Beta task",
                description = "Different work",
                agent = "plan",
            },
        });
        await using var session = await server.CreateSessionAsync(workspacePath: workspace, createSessionOnStart: false);

        var catalog = (IOpenCodeSessionCatalogSession)session;
        var all = await catalog.ListSessionsAsync();
        var filtered = await catalog.ListSessionsAsync(new OpenCodeSessionCatalogQuery("alpha", 1));
        var alpha = await catalog.GetSessionAsync("ses-alpha");

        Assert.Equal(2, all.Count);
        Assert.Single(filtered);
        Assert.Equal("ses-alpha", filtered[0].Reference.SessionId);
        Assert.NotNull(alpha);
        Assert.Equal("Alpha task", alpha!.Reference.Title);
        Assert.Equal("Inspect routing", alpha.Reference.Description);
        Assert.Equal("build", alpha.Reference.Agent);
        Assert.Equal("openai", alpha.Reference.Model?.ProviderId);
        Assert.Equal("gpt-5.5", alpha.Reference.Model?.ModelId);
        Assert.Equal("low", alpha.Reference.Model?.Variant);
        Assert.Equal(created, alpha.CreatedAt);
        Assert.Equal(updated, alpha.UpdatedAt);
        Assert.True(alpha.IsShared);
        Assert.Equal(new Uri("https://share.example/ses-alpha"), alpha.ShareUri);
        Assert.Equal(workspace, alpha.WorkspacePath);
        Assert.True(session.Capabilities.SupportsSessionCatalog);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Supported, session.Capabilities.SessionCatalogRouteState);
    }

    [Fact]
    public async Task RuntimeSessionCatalogFailsClosedWhenListRouteIsMissing()
    {
        using var server = new FakeOpenCodeServer();
        server.DisableSessionCatalogRoute();
        await using var session = await server.CreateSessionAsync(createSessionOnStart: false);

        var error = await Assert.ThrowsAsync<NotSupportedException>(() =>
            ((IOpenCodeSessionCatalogSession)session).ListSessionsAsync());

        Assert.Contains("session catalog", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.False(session.Capabilities.SupportsSessionCatalog);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Unsupported, session.Capabilities.SessionCatalogRouteState);
    }

    [Fact]
    public async Task RuntimeDiscoversChildSessionsFromSubtaskParts()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();

        server.SetMessages(session.SessionId,
        [
            new
            {
                info = new { id = "msg-child", role = "assistant", agent = "assistant", time = new { created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() } },
                parts = new object[] { new { type = "subtask", id = "ses-from-part", title = "Part child", description = "From part", callID = "call-child" } },
            },
        ]);
        server.PushEvent("message.updated", new { sessionID = session.SessionId });

        await WaitUntilAsync(
            () => session.Capabilities.ChildSessions.Any(child => child.SessionId == "ses-from-part"),
            TimeSpan.FromSeconds(3));

        Assert.Contains(
            session.Messages.SelectMany(message => message.Parts).OfType<OpenCodeChildSessionMessagePart>(),
            part => part.Reference.SessionId == "ses-from-part");
        var child = Assert.Single(session.Capabilities.ChildSessions);
        Assert.Equal("ses-from-part", child.SessionId);
        Assert.Equal("Part child", child.Title);
    }

    [Fact]
    public async Task RuntimeMergesRouteChildrenWithTranscriptChildReferences()
    {
        using var server = new FakeOpenCodeServer();
        server.SetChildrenPayload(new object[]
        {
            new { id = "ses-route-child", title = "Route child", description = "From /children", agent = "explore" },
        });
        await using var session = await server.CreateSessionAsync();

        server.SetMessages(session.SessionId,
        [
            new
            {
                info = new { id = "msg-child", role = "assistant", agent = "assistant", time = new { created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() } },
                parts = new object[] { new { type = "subtask", id = "ses-part-child", title = "Part child", description = "From part", callID = "call-child" } },
            },
        ]);
        server.PushEvent("message.updated", new { sessionID = session.SessionId });

        await WaitUntilAsync(
            () => session.Capabilities.ChildSessions.Any(child => child.SessionId == "ses-route-child")
                && session.Capabilities.ChildSessions.Any(child => child.SessionId == "ses-part-child"),
            TimeSpan.FromSeconds(3));

        var routeChild = session.Capabilities.ChildSessions.Single(child => child.SessionId == "ses-route-child");
        var partChild = session.Capabilities.ChildSessions.Single(child => child.SessionId == "ses-part-child");
        Assert.Equal(session.SessionId, routeChild.ParentSessionId);
        Assert.Equal("Route child", routeChild.Title);
        Assert.Equal(session.SessionId, partChild.ParentSessionId);
        Assert.Equal("msg-child", partChild.SourceMessageId);

        var listed = await ((IOpenCodeSessionCatalogSession)session).ListChildSessionsAsync(session.SessionId);
        Assert.Contains(listed, child => child.SessionId == "ses-route-child");
        Assert.Contains(listed, child => child.SessionId == "ses-part-child");
    }

    [Fact]
    public async Task DirectChildSessionListingFailsClosedWhenChildrenRouteIsMissingButCatalogRemainsSupported()
    {
        using var server = new FakeOpenCodeServer();
        server.DisableChildrenRoute();
        server.SetSessionCatalogPayload(new object[]
        {
            new { id = "ses-catalog", title = "Catalog session" },
        });
        await using var session = await server.CreateSessionAsync();

        server.SetMessages(session.SessionId,
        [
            new
            {
                info = new { id = "msg-child", role = "assistant", agent = "assistant", time = new { created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() } },
                parts = new object[] { new { type = "subtask", id = "ses-part-child", title = "Part child", description = "From transcript", callID = "call-child" } },
            },
        ]);
        server.PushEvent("message.updated", new { sessionID = session.SessionId });

        await WaitUntilAsync(
            () => session.Capabilities.ChildSessions.Any(child => child.SessionId == "ses-part-child"),
            TimeSpan.FromSeconds(3));

        var catalog = (IOpenCodeSessionCatalogSession)session;
        var all = await catalog.ListSessionsAsync();
        var item = await catalog.GetSessionAsync("ses-catalog");
        var error = await Assert.ThrowsAsync<NotSupportedException>(() => catalog.ListChildSessionsAsync(session.SessionId));

        Assert.Single(all);
        Assert.NotNull(item);
        Assert.Contains("child session", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(session.Capabilities.ChildSessions, child => child.SessionId == "ses-part-child");
        Assert.True(session.Capabilities.SupportsSessionCatalog);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Supported, session.Capabilities.SessionCatalogRouteState);
    }

    [Fact]
    public async Task RuntimeRecallsCompactedRangeAndExecutesActionsThroughRoutes()
    {
        using var server = new FakeOpenCodeServer();
        server.SetProviderPayload(new
        {
            connected = new[] { "anthropic" },
            @default = new Dictionary<string, string> { ["anthropic"] = "claude-opus" },
            all = new object[]
            {
                new
                {
                    id = "anthropic",
                    name = "Anthropic",
                    models = new Dictionary<string, object>
                    {
                        ["claude-opus"] = new
                        {
                            id = "claude-opus",
                            providerID = "anthropic",
                            name = "Claude Opus",
                            capabilities = new { reasoning = true, toolcall = true },
                        },
                    },
                },
            },
        });
        server.SetMessages(server.SessionId, [server.CreateUserMessage("msg-user", "please help"), server.CreateAssistantMessage("msg-assistant", "ready")]);
        var archivedMessages = new[]
        {
            server.CreateUserMessage("msg-archive-user", "archived prompt"),
            server.CreateAssistantMessage("msg-archive-work", "archived work", "msg-archive-user", "tool-calls"),
            server.CreateAssistantMessage("msg-archive-final", "archived turn", "msg-archive-user", "stop"),
        };
        var descriptor = server.CreateArchiveDescriptor("archive-1", "revision-1", "marker-1", "tail-1", "msg-compact", archivedMessages);
        server.SetTranscriptWindowDescriptors(descriptor);
        server.SetCompactedRangePayload(new
        {
            reference = new { markerID = "marker-1", tailStartID = "tail-1", messageID = "marker-1", sourceMessageID = "msg-compact" },
            notice = "Loaded archive",
            complete = true,
            status = "complete",
            sourceGeneration = "generation-1",
            archiveID = "archive-1",
            archiveRevision = "revision-1",
            messages = archivedMessages,
            turns = new object[]
            {
                new
                {
                    id = "turn:msg-archive-user",
                    startMessageID = "msg-archive-user",
                    messageIDs = new[] { "msg-archive-user", "msg-archive-work", "msg-archive-final" },
                    intermediateMessageIDs = new[] { "msg-archive-work" },
                    compactionBoundaryMessageIDs = Array.Empty<string>(),
                    finalOutputMessageID = "msg-archive-final",
                    status = "complete",
                },
            },
        });
        server.SetShareUri(new Uri("https://example.com/share/existing"));
        await using var session = await server.CreateSessionAsync();

        Assert.True(session.Capabilities.SupportsCompactionRecall);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Supported, session.Capabilities.CompactionRecallRouteState);

        var range = await ((IOpenCodeTranscriptWindowSession)session).RecallCompactedRangeAsync(
            descriptor);
        Assert.Equal("Loaded archive", range.Notice);
        Assert.Equal("marker-1", range.Reference.MarkerId);
        Assert.Equal("tail-1", range.Reference.TailStartMessageId);
        Assert.Equal("msg-compact", range.Reference.SourceMessageId);
        Assert.NotNull(server.LastCompactedRangePathAndQuery);
        Assert.Contains("marker=marker-1", server.LastCompactedRangePathAndQuery, StringComparison.Ordinal);
        Assert.Contains("tail_start_id=tail-1", server.LastCompactedRangePathAndQuery, StringComparison.Ordinal);
        Assert.Contains("message_id=marker-1", server.LastCompactedRangePathAndQuery, StringComparison.Ordinal);
        Assert.Contains("source_message_id=msg-compact", server.LastCompactedRangePathAndQuery, StringComparison.Ordinal);
        Assert.Contains(range.Messages, message => message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "archived turn"));
        var archiveBoundary = Assert.Single(range.WorkBoundaries);
        Assert.Equal("msg-archive-user", archiveBoundary.StartMessageId);
        Assert.Equal(["msg-archive-work"], archiveBoundary.IntermediateMessageIds);
        Assert.Equal("msg-archive-final", archiveBoundary.FinalOutputMessageId);
        Assert.True(session.Capabilities.SupportsCompactionRecall);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Supported, session.Capabilities.CompactionRecallRouteState);

        var fork = await ((IOpenCodeRuntimeActionSession)session).ExecuteRuntimeActionAsync(OpenCodeRuntimeActionKind.Fork);
        Assert.Equal("ses-fork", fork.SessionReference?.SessionId);
        Assert.Equal(session.SessionId, fork.SessionReference?.ParentSessionId);
        Assert.Null(fork.SessionReference?.SourceMessageId);
        Assert.Equal($"/session/{session.SessionId}/fork", server.LastRuntimeActionPath);
        Assert.Null(server.LastRuntimeActionBodyJson);

        await ((IOpenCodeRuntimeActionSession)session).ExecuteRuntimeActionAsync(OpenCodeRuntimeActionKind.Compact);
        Assert.Equal("POST", server.LastRuntimeActionMethod);
        Assert.Equal($"/session/{session.SessionId}/summarize", server.LastRuntimeActionPath);
        Assert.NotNull(server.LastRuntimeActionBodyJson);
        using (var compact = JsonDocument.Parse(server.LastRuntimeActionBodyJson!))
        {
            Assert.Equal("anthropic", compact.RootElement.GetProperty("providerID").GetString());
            Assert.Equal("claude-opus", compact.RootElement.GetProperty("modelID").GetString());
        }

        await ((IOpenCodeRuntimeActionSession)session).ExecuteRuntimeActionAsync(OpenCodeRuntimeActionKind.Undo);
        Assert.Equal($"/session/{session.SessionId}/revert", server.LastRuntimeActionPath);
        Assert.NotNull(server.LastRuntimeActionBodyJson);
        using (var undo = JsonDocument.Parse(server.LastRuntimeActionBodyJson!))
        {
            Assert.Equal("msg-user", undo.RootElement.GetProperty("messageID").GetString());
        }

        await ((IOpenCodeRuntimeActionSession)session).ExecuteRuntimeActionAsync(OpenCodeRuntimeActionKind.Unshare);
        Assert.Equal("DELETE", server.LastRuntimeActionMethod);
        Assert.Equal($"/session/{session.SessionId}/share", server.LastRuntimeActionPath);
    }

    [Fact]
    public async Task RuntimeCompactedRangeRecallUsesRequestedMarkerSpecificPayload()
    {
        using var server = new FakeOpenCodeServer();
        var secondMessages = new[] { server.CreateAssistantMessage("msg-archive-2", "second archive") };
        var thirdMessages = new[] { server.CreateAssistantMessage("msg-archive-3", "third archive") };
        var secondDescriptor = server.CreateArchiveDescriptor("archive-2", "revision-2", "marker-2", "tail-2", "msg-compact-2", secondMessages);
        var thirdDescriptor = server.CreateArchiveDescriptor("archive-3", "revision-3", "marker-3", "tail-3", "msg-compact-3", thirdMessages) with
        {
            PrecedingSummaryMessageId = secondDescriptor.SummaryMessageId,
            PrecedingSummaryMarkerId = secondDescriptor.MarkerId,
        };
        var precedingSummary = server.CreateReasoningSummaryMessage(
            secondDescriptor.SummaryMessageId,
            secondDescriptor.MarkerId,
            "# Prior summary\n\n- Kept as **Markdown**",
            "Updating prior summary");
        server.SetTranscriptWindowDescriptors(secondDescriptor, thirdDescriptor);
        server.SetCompactedRangePayload("marker-2", new
        {
            reference = new { markerID = "marker-2", tailStartID = "tail-2", messageID = "marker-2", sourceMessageID = "msg-compact-2" },
            messages = secondMessages,
            complete = true,
            status = "complete",
            sourceGeneration = "generation-1",
            archiveID = "archive-2",
            archiveRevision = "revision-2",
            turns = Array.Empty<object>(),
        });
        server.SetCompactedRangePayload("marker-3", new
        {
            reference = new { markerID = "marker-3", tailStartID = "tail-3", messageID = "marker-3", sourceMessageID = "msg-compact-3" },
            messages = thirdMessages,
            complete = true,
            status = "complete",
            sourceGeneration = "generation-1",
            archiveID = "archive-3",
            archiveRevision = "revision-3",
            precedingSummary,
            turns = Array.Empty<object>(),
        });
        await using var session = await server.CreateSessionAsync();

        var range = await ((IOpenCodeTranscriptWindowSession)session).RecallCompactedRangeAsync(
            thirdDescriptor);

        Assert.Equal("marker-3", range.Reference.MarkerId);
        Assert.Equal("tail-3", range.Reference.TailStartMessageId);
        Assert.Equal("msg-compact-3", range.Reference.SourceMessageId);
        Assert.Equal("third archive", Assert.Single(range.Messages).Parts.OfType<OpenCodeTextMessagePart>().Single().Text);
        Assert.Equal(secondDescriptor.SummaryMessageId, range.PrecedingSummaryMessage?.Id);
        Assert.Equal("Updating prior summary", range.PrecedingSummaryMessage?.Parts.OfType<OpenCodeReasoningMessagePart>().Single().Text);
        Assert.Equal("# Prior summary\n\n- Kept as **Markdown**", range.PrecedingSummaryMessage?.Parts.OfType<OpenCodeTextMessagePart>().Single().Text);
        Assert.NotNull(server.LastCompactedRangePathAndQuery);
        Assert.Contains("marker=marker-3", server.LastCompactedRangePathAndQuery, StringComparison.Ordinal);
        Assert.DoesNotContain("marker=marker-2", server.LastCompactedRangePathAndQuery, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CompactActionPersistsHostIncidentAndCapturesSanitizedSidecarFragment()
    {
        using var server = new FakeOpenCodeServer();
        var diagnosticsRoot = CreateTemporaryDirectory();
        try
        {
            server.SetProviderPayload(new
            {
                connected = new[] { "anthropic" },
                @default = new Dictionary<string, string> { ["anthropic"] = "claude-opus" },
                all = new object[]
                {
                    new
                    {
                        id = "anthropic",
                        name = "Anthropic",
                        models = new Dictionary<string, object>
                        {
                            ["claude-opus"] = new
                            {
                                id = "claude-opus",
                                providerID = "anthropic",
                                name = "Claude Opus",
                                capabilities = new { reasoning = true, toolcall = true },
                            },
                        },
                    },
                },
            });
            server.SetMessages(server.SessionId,
            [
                server.CreateUserMessage("msg-private-user", "private prompt text"),
                server.CreateAssistantMessage("msg-private-assistant", "private response text", "msg-private-user", "stop"),
            ]);
            await using var session = await server.CreateSessionAsync(
                preferredModel: new OpenCodeModelSelection("anthropic", "claude-opus"),
                compactionIncidentDiagnosticsRoot: diagnosticsRoot);

            await ((IOpenCodeRuntimeActionSession)session).ExecuteRuntimeActionAsync(OpenCodeRuntimeActionKind.Compact);

            Assert.Matches("^ocac-[a-f0-9]{24}$", server.LastRuntimeActionDiagnosticHeader ?? string.Empty);
            await WaitUntilAsync(
                () => Directory.GetFiles(diagnosticsRoot, "*.host.jsonl").SingleOrDefault() is { } file
                    && File.ReadAllText(file).Contains("\"layer\":\"sidecar.fragment\",\"action\":\"captured\"", StringComparison.Ordinal),
                TimeSpan.FromSeconds(3));
            var incidentFile = Assert.Single(Directory.GetFiles(diagnosticsRoot, "*.host.jsonl"));
            var incident = File.ReadAllText(incidentFile);
            Assert.Contains("runtime.action", incident, StringComparison.Ordinal);
            Assert.Contains("sidecar.summarize.route", incident, StringComparison.Ordinal);
            using var manifest = JsonDocument.Parse(File.ReadAllText(Assert.Single(Directory.GetFiles(diagnosticsRoot, "*.manifest.json"))));
            Assert.True(manifest.RootElement.GetProperty("coverage").GetProperty("A").GetBoolean());
            Assert.True(manifest.RootElement.GetProperty("coverage").GetProperty("B").GetBoolean());
            Assert.DoesNotContain(server.SessionId, incident, StringComparison.Ordinal);
            Assert.DoesNotContain("msg-private-user", incident, StringComparison.Ordinal);
            Assert.DoesNotContain("private prompt text", incident, StringComparison.Ordinal);
            Assert.DoesNotContain("private response text", incident, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(diagnosticsRoot, recursive: true);
        }
    }

    [Fact]
    public async Task RuntimeCompactedRangeRecallRejectsMismatchedReferenceEcho()
    {
        using var server = new FakeOpenCodeServer();
        var archivedMessages = new[] { server.CreateAssistantMessage("msg-archive", "wrong archive") };
        var descriptor = server.CreateArchiveDescriptor("archive-1", "revision-1", "marker-1", "tail-1", "msg-compact", archivedMessages);
        server.SetTranscriptWindowDescriptors(descriptor);
        server.SetCompactedRangePayload(new
        {
            reference = new { markerID = "marker-other", tailStartID = "tail-1", messageID = "marker-1", sourceMessageID = "msg-compact" },
            messages = archivedMessages,
            complete = true,
            status = "complete",
            sourceGeneration = "generation-1",
            archiveID = "archive-1",
            archiveRevision = "revision-1",
        });
        await using var session = await server.CreateSessionAsync();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ((IOpenCodeTranscriptWindowSession)session).RecallCompactedRangeAsync(
                descriptor));

        Assert.Contains("different compaction row", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task RuntimeCompactedRangeRecallRequiresReferenceEchoForRequestedIdentity()
    {
        using var server = new FakeOpenCodeServer();
        var archivedMessages = new[] { server.CreateAssistantMessage("msg-archive", "archive without echo") };
        var descriptor = server.CreateArchiveDescriptor("archive-1", "revision-1", "marker-1", "tail-1", "msg-compact", archivedMessages);
        server.SetTranscriptWindowDescriptors(descriptor);
        server.SetCompactedRangePayload(new
        {
            messages = archivedMessages,
            complete = true,
            status = "complete",
            sourceGeneration = "generation-1",
            archiveID = "archive-1",
            archiveRevision = "revision-1",
        });
        await using var session = await server.CreateSessionAsync();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ((IOpenCodeTranscriptWindowSession)session).RecallCompactedRangeAsync(
                descriptor));

        Assert.Contains("echo", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CompactionRecallFailsClosedWhenRuntimeRouteIsMissing()
    {
        using var server = new FakeOpenCodeServer();
        var archivedMessages = new[] { server.CreateAssistantMessage("msg-archive", "archive") };
        var descriptor = server.CreateArchiveDescriptor("archive-1", "revision-1", "marker-1", "tail-1", "msg-compact", archivedMessages);
        server.SetTranscriptWindowDescriptors(descriptor);
        server.DisableCompactionRecallRoute();
        await using var session = await server.CreateSessionAsync();

        Assert.True(session.Capabilities.SupportsCompactionRecall);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Supported, session.Capabilities.CompactionRecallRouteState);

        var error = await Assert.ThrowsAsync<NotSupportedException>(() =>
            ((IOpenCodeTranscriptWindowSession)session).RecallCompactedRangeAsync(
                descriptor));

        Assert.Contains("compacted transcript range", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.False(session.Capabilities.SupportsCompactionRecall);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Unsupported, session.Capabilities.CompactionRecallRouteState);
    }

    [Fact]
    public async Task RuntimeActionOptionsGateActionsThatNeedPriorUserMessages()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();

        Assert.Contains(session.Capabilities.RuntimeActions, action => action.Kind == OpenCodeRuntimeActionKind.Compact && action.IsDisabled);
        Assert.Contains(session.Capabilities.RuntimeActions, action => action.Kind == OpenCodeRuntimeActionKind.Undo && action.IsDisabled);
        Assert.Contains(session.Capabilities.RuntimeActions, action => action.Kind == OpenCodeRuntimeActionKind.Fork && action.IsDisabled);
        Assert.Contains(session.Capabilities.RuntimeActions, action => action.Kind == OpenCodeRuntimeActionKind.Redo && action.IsDisabled);
        Assert.Contains(session.Capabilities.RuntimeActions, action => action.Kind == OpenCodeRuntimeActionKind.Unshare && action.IsDisabled);

        server.SetMessages(session.SessionId, [server.CreateUserMessage("msg-user", "please help")]);
        server.PushEvent("message.updated", new { sessionID = session.SessionId });

        await WaitUntilAsync(
            () => session.Capabilities.RuntimeActions.Any(action => action.Kind == OpenCodeRuntimeActionKind.Compact && !action.IsDisabled),
            TimeSpan.FromSeconds(3));

        Assert.Contains(session.Capabilities.RuntimeActions, action => action.Kind == OpenCodeRuntimeActionKind.Undo && !action.IsDisabled);
        Assert.Contains(session.Capabilities.RuntimeActions, action => action.Kind == OpenCodeRuntimeActionKind.Fork && !action.IsDisabled);
    }

    [Fact]
    public async Task RuntimeActionOptionsUseVisibleUserMessagesBeforeRevertBoundary()
    {
        using var server = new FakeOpenCodeServer();
        server.SetRevertMessageId("msg-003");
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-001", "visible"),
            server.CreateAssistantMessage("msg-002", "answer"),
            server.CreateUserMessage("msg-003", "reverted"),
            server.CreateUserMessage("msg-004", "also reverted"),
        ]);
        await using var session = await server.CreateSessionAsync();

        Assert.Contains(session.Capabilities.RuntimeActions, action => action.Kind == OpenCodeRuntimeActionKind.Compact && !action.IsDisabled);
        Assert.Contains(session.Capabilities.RuntimeActions, action => action.Kind == OpenCodeRuntimeActionKind.Undo && !action.IsDisabled);
        Assert.Contains(session.Capabilities.RuntimeActions, action => action.Kind == OpenCodeRuntimeActionKind.Fork && !action.IsDisabled);
        Assert.Contains(session.Capabilities.RuntimeActions, action => action.Kind == OpenCodeRuntimeActionKind.Redo && !action.IsDisabled);
    }

    [Fact]
    public async Task RuntimeProjectionHidesRevertedMessagesByLiveOrderNotLexicalIdOrder()
    {
        using var server = new FakeOpenCodeServer();
        server.SetRevertMessageId("msg-002");
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-010", "visible even though lexically after cursor"),
            server.CreateAssistantMessage("msg-011", "visible answer"),
            server.CreateUserMessage("msg-002", "reverted cursor"),
            server.CreateAssistantMessage("msg-001", "hidden even though lexically before cursor"),
        ]);

        await using var session = await server.CreateSessionAsync();

        Assert.Equal(["msg-010", "msg-011"], session.Messages.Select(message => message.Id).ToArray());
        var undo = Assert.Single(session.Capabilities.RuntimeActions, action => action.Kind == OpenCodeRuntimeActionKind.Undo);
        Assert.False(undo.IsDisabled);
        Assert.True(undo.SupportsSourceMessage);
        Assert.Equal(["msg-010"], undo.SupportedSourceMessageIds);
    }

    [Fact]
    public async Task RuntimeSelectedSourceUndoAndRedoEachMaterializeOneTranscriptWindow()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-first", "first"),
            server.CreateAssistantMessage("msg-answer", "answer"),
            server.CreateUserMessage("msg-second", "second"),
            server.CreateAssistantMessage("msg-tail", "tail"),
        ]);
        await using var session = await server.CreateSessionAsync();

        var transcriptRequestsBeforeUndo = server.CountRequests($"/session/{session.SessionId}/transcript_window");
        await ((IOpenCodeRuntimeActionSession)session).ExecuteRuntimeActionAsync(
            new OpenCodeRuntimeActionInvocation(OpenCodeRuntimeActionKind.Undo)
            {
                SourceMessageId = "msg-second",
            });

        await WaitUntilAsync(
            () => session.Messages.Select(message => message.Id).SequenceEqual(["msg-first", "msg-answer"]),
            TimeSpan.FromSeconds(3));
        Assert.Equal($"/session/{session.SessionId}/revert", server.LastRuntimeActionPath);
        Assert.NotNull(server.LastRuntimeActionBodyJson);
        using (var undo = JsonDocument.Parse(server.LastRuntimeActionBodyJson!))
        {
            Assert.Equal("msg-second", undo.RootElement.GetProperty("messageID").GetString());
        }

        await WaitUntilAsync(
            () => server.CountRequests($"/session/{session.SessionId}/transcript_window") == transcriptRequestsBeforeUndo + 1,
            TimeSpan.FromSeconds(3));
        Assert.Equal(["msg-first", "msg-answer"], session.Messages.Select(message => message.Id).ToArray());

        var transcriptRequestsBeforeRedo = server.CountRequests($"/session/{session.SessionId}/transcript_window");
        await ((IOpenCodeRuntimeActionSession)session).ExecuteRuntimeActionAsync(OpenCodeRuntimeActionKind.Redo);

        await WaitUntilAsync(
            () => session.Messages.Select(message => message.Id).SequenceEqual(["msg-first", "msg-answer", "msg-second", "msg-tail"]),
            TimeSpan.FromSeconds(3));
        Assert.Equal($"/session/{session.SessionId}/unrevert", server.LastRuntimeActionPath);

        await WaitUntilAsync(
            () => server.CountRequests($"/session/{session.SessionId}/transcript_window") == transcriptRequestsBeforeRedo + 1,
            TimeSpan.FromSeconds(3));
        Assert.Equal(["msg-first", "msg-answer", "msg-second", "msg-tail"], session.Messages.Select(message => message.Id).ToArray());
    }

    [Fact]
    public async Task RuntimeNewPromptAfterRevertClearsLocalProjectionCursor()
    {
        using var server = new FakeOpenCodeServer();
        server.SetRevertMessageId("msg-second");
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-first", "first"),
            server.CreateAssistantMessage("msg-answer", "answer"),
            server.CreateUserMessage("msg-second", "second"),
        ]);
        await using var session = await server.CreateSessionAsync();

        Assert.Equal(["msg-first", "msg-answer"], session.Messages.Select(message => message.Id).ToArray());

        await session.SubmitAsync("new prompt after revert");

        Assert.Contains(session.Messages, message => message.Role == OpenCodeMessageRole.User
            && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "new prompt after revert"));
    }

    [Fact]
    public async Task RuntimeActionOptionsDisableUserMessageActionsWhenRevertHidesAllUserMessages()
    {
        using var server = new FakeOpenCodeServer();
        server.SetRevertMessageId("msg-001");
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-001", "reverted"),
            server.CreateUserMessage("msg-002", "also reverted"),
        ]);
        await using var session = await server.CreateSessionAsync();

        Assert.Contains(session.Capabilities.RuntimeActions, action => action.Kind == OpenCodeRuntimeActionKind.Compact && action.IsDisabled);
        Assert.Contains(session.Capabilities.RuntimeActions, action => action.Kind == OpenCodeRuntimeActionKind.Undo && action.IsDisabled);
        Assert.Contains(session.Capabilities.RuntimeActions, action => action.Kind == OpenCodeRuntimeActionKind.Fork && action.IsDisabled);
        Assert.Contains(session.Capabilities.RuntimeActions, action => action.Kind == OpenCodeRuntimeActionKind.Redo && !action.IsDisabled);
    }

    [Fact]
    public async Task RuntimeActionExecutionRejectsMissingAndDisabledActionsBeforePosting()
    {
        using var server = new FakeOpenCodeServer();
        await using var noUserSession = await server.CreateSessionAsync();

        var disabled = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ((IOpenCodeRuntimeActionSession)noUserSession).ExecuteRuntimeActionAsync(OpenCodeRuntimeActionKind.Compact));
        Assert.Contains("prior user message", disabled.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Null(server.LastRuntimeActionPath);

        using var unavailableServer = new FakeOpenCodeServer();
        await using var unavailableSession = await unavailableServer.CreateSessionAsync();

        await Assert.ThrowsAsync<NotSupportedException>(() =>
            ((IOpenCodeRuntimeActionSession)unavailableSession).ExecuteRuntimeActionAsync((OpenCodeRuntimeActionKind)999));
        Assert.Null(unavailableServer.LastRuntimeActionPath);
    }

    [Fact]
    public async Task RuntimeUndoTargetsLastVisibleUserMessageBeforeRevertBoundary()
    {
        using var server = new FakeOpenCodeServer();
        server.SetRevertMessageId("msg-005");
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-001", "first"),
            server.CreateAssistantMessage("msg-002", "answer"),
            server.CreateUserMessage("msg-003", "last visible"),
            server.CreateAssistantMessage("msg-004", "answer"),
            server.CreateUserMessage("msg-005", "reverted"),
        ]);
        await using var session = await server.CreateSessionAsync();

        await ((IOpenCodeRuntimeActionSession)session).ExecuteRuntimeActionAsync(OpenCodeRuntimeActionKind.Undo);

        Assert.Equal($"/session/{session.SessionId}/revert", server.LastRuntimeActionPath);
        Assert.NotNull(server.LastRuntimeActionBodyJson);
        using var undo = JsonDocument.Parse(server.LastRuntimeActionBodyJson!);
        Assert.Equal("msg-003", undo.RootElement.GetProperty("messageID").GetString());
    }

    [Fact]
    public async Task RuntimeForkWithoutSourceAtLiveTailPostsNoMessageBoundary()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-001", "first fork point"),
            server.CreateAssistantMessage("msg-002", "answer"),
            server.CreateUserMessage("msg-003", "latest fork point"),
        ]);
        await using var session = await server.CreateSessionAsync();

        var result = await ((IOpenCodeRuntimeActionSession)session).ExecuteRuntimeActionAsync(OpenCodeRuntimeActionKind.Fork);

        Assert.Equal("ses-fork", result.SessionReference?.SessionId);
        Assert.Null(result.SessionReference?.SourceMessageId);
        Assert.Equal($"/session/{session.SessionId}/fork", server.LastRuntimeActionPath);
        Assert.Equal("POST", server.LastRuntimeActionMethod);
        Assert.Null(server.LastRuntimeActionBodyJson);
    }

    [Fact]
    public async Task RuntimeForkWithoutSourceAfterRevertUsesRevertBoundary()
    {
        using var server = new FakeOpenCodeServer();
        server.SetRevertMessageId("msg-003");
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-001", "visible fork point"),
            server.CreateAssistantMessage("msg-002", "answer"),
            server.CreateUserMessage("msg-003", "hidden reverted fork point"),
            server.CreateAssistantMessage("msg-004", "hidden answer"),
        ]);
        await using var session = await server.CreateSessionAsync();

        var result = await ((IOpenCodeRuntimeActionSession)session).ExecuteRuntimeActionAsync(OpenCodeRuntimeActionKind.Fork);

        Assert.Equal("ses-fork", result.SessionReference?.SessionId);
        Assert.Null(result.SessionReference?.SourceMessageId);
        Assert.Equal($"/session/{session.SessionId}/fork", server.LastRuntimeActionPath);
        Assert.NotNull(server.LastRuntimeActionBodyJson);
        using var fork = JsonDocument.Parse(server.LastRuntimeActionBodyJson!);
        Assert.Equal("msg-003", fork.RootElement.GetProperty("messageID").GetString());
    }

    [Fact]
    public async Task RuntimeForkUsesExplicitCurrentLiveSourceMessageBoundary()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-001", "first fork point"),
            server.CreateAssistantMessage("msg-002", "answer"),
            server.CreateUserMessage("msg-003", "latest fork point"),
        ]);
        await using var session = await server.CreateSessionAsync();

        var result = await ((IOpenCodeRuntimeActionSession)session).ExecuteRuntimeActionAsync(
            new OpenCodeRuntimeActionInvocation(OpenCodeRuntimeActionKind.Fork)
            {
                SourceMessageId = "msg-001",
            });

        Assert.Equal("ses-fork", result.SessionReference?.SessionId);
        Assert.Equal("msg-001", result.SessionReference?.SourceMessageId);
        Assert.Equal($"/session/{session.SessionId}/fork", server.LastRuntimeActionPath);
        Assert.NotNull(server.LastRuntimeActionBodyJson);
        using var fork = JsonDocument.Parse(server.LastRuntimeActionBodyJson!);
        Assert.Equal("msg-001", fork.RootElement.GetProperty("messageID").GetString());
    }

    [Fact]
    public async Task RuntimeForkRejectsExplicitRevertedSourceMessageBeforePosting()
    {
        using var server = new FakeOpenCodeServer();
        server.SetRevertMessageId("msg-003");
        server.SetMessages(server.SessionId,
        [
            server.CreateUserMessage("msg-001", "visible fork point"),
            server.CreateAssistantMessage("msg-002", "answer"),
            server.CreateUserMessage("msg-003", "reverted fork point"),
        ]);
        await using var session = await server.CreateSessionAsync();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ((IOpenCodeRuntimeActionSession)session).ExecuteRuntimeActionAsync(
                new OpenCodeRuntimeActionInvocation(OpenCodeRuntimeActionKind.Fork)
                {
                    SourceMessageId = "msg-003",
                }));

        Assert.Contains("current live user message", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Null(server.LastRuntimeActionPath);
    }

    [Fact]
    public async Task RuntimeForkRejectsImportedOrUnknownSourceMessageBeforePosting()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId, [server.CreateUserMessage("msg-live", "live fork point")]);
        await using var session = await server.CreateSessionAsync();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ((IOpenCodeRuntimeActionSession)session).ExecuteRuntimeActionAsync(
                new OpenCodeRuntimeActionInvocation(OpenCodeRuntimeActionKind.Fork)
                {
                    SourceMessageId = "msg-imported",
                }));

        Assert.Contains("current live user message", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Null(server.LastRuntimeActionPath);
    }

    [Fact]
    public async Task RuntimeRedoPostsUnrevertRoute()
    {
        using var server = new FakeOpenCodeServer();
        server.SetRevertMessageId("msg-003");
        await using var session = await server.CreateSessionAsync();

        await ((IOpenCodeRuntimeActionSession)session).ExecuteRuntimeActionAsync(OpenCodeRuntimeActionKind.Redo);

        Assert.Equal($"/session/{session.SessionId}/unrevert", server.LastRuntimeActionPath);
        Assert.Equal("POST", server.LastRuntimeActionMethod);
    }

    [Fact]
    public async Task RuntimeShareStatePopulatesOptionsAndReusesExistingUrl()
    {
        using var server = new FakeOpenCodeServer();
        var shareUri = new Uri("https://example.com/share/existing");
        server.SetShareUri(shareUri);
        await using var session = await server.CreateSessionAsync();

        var share = Assert.Single(session.Capabilities.RuntimeActions, action => action.Kind == OpenCodeRuntimeActionKind.Share);
        var unshare = Assert.Single(session.Capabilities.RuntimeActions, action => action.Kind == OpenCodeRuntimeActionKind.Unshare);
        Assert.Equal(shareUri, share.ShareUri);
        Assert.Equal(shareUri, unshare.ShareUri);
        Assert.False(unshare.IsDisabled);

        var result = await ((IOpenCodeRuntimeActionSession)session).ExecuteRuntimeActionAsync(OpenCodeRuntimeActionKind.Share);

        Assert.Equal(shareUri, result.ShareUri);
        Assert.Null(server.LastRuntimeActionPath);
    }

    [Fact]
    public async Task RuntimeFreshSharePostsShareRouteAndParsesReturnedUrl()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();

        var result = await ((IOpenCodeRuntimeActionSession)session).ExecuteRuntimeActionAsync(OpenCodeRuntimeActionKind.Share);

        Assert.Equal($"/session/{session.SessionId}/share", server.LastRuntimeActionPath);
        Assert.Equal("POST", server.LastRuntimeActionMethod);
        Assert.Equal(new Uri("https://example.com/share/ses"), result.ShareUri);
    }

    [Fact]
    public async Task RuntimeActionExecutionErrorsFailClosedAndRefreshCurrentState()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId, [server.CreateUserMessage("msg-001", "compact this")]);
        await using var session = await server.CreateSessionAsync();
        server.FailNextRuntimeAction();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ((IOpenCodeRuntimeActionSession)session).ExecuteRuntimeActionAsync(OpenCodeRuntimeActionKind.Undo));

        Assert.Contains("runtime action failed", session.LastError, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(OpenCodeSessionState.Running, session.State);
        Assert.Contains(session.Capabilities.RuntimeActions, action => action.Kind == OpenCodeRuntimeActionKind.Compact && !action.IsDisabled);
    }

    [Fact]
    public async Task SnapshotImportRejectsBodyBearingToolMessagesBeforeSourceAccess()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync(createSessionOnStart: false);
        var snapshot = CreateReadySnapshot(OpenCodeSessionCapabilities.Empty) with
        {
            Messages =
            [
                new OpenCodeMessage(
                    "message-imported-tools",
                    OpenCodeMessageRole.Assistant,
                    DateTimeOffset.UnixEpoch,
                    [new OpenCodeToolMessagePart("call-read", "read", OpenCodeToolStatus.Completed, null, null, null)],
                    new OpenCodeMessageMetadata(null, null),
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
            ],
        };

        var exception = await Assert.ThrowsAsync<InvalidDataException>(() => session.ImportSnapshotAsync(snapshot));

        Assert.Contains("Body-free", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, server.CountRequests($"/session/{snapshot.SessionId}"));
        Assert.Empty(session.Messages);
    }

    [Fact]
    public async Task SnapshotImportRejectsBodyBearingMessagesBeforeRuntimeActionProjection()
    {
        using var server = new FakeOpenCodeServer();
        server.SetRevertMessageId("msg-003");
        await using var session = await server.CreateSessionAsync(createSessionOnStart: false);
        var snapshot = new OpenCodeSessionSnapshot(
            OpenCodeSessionSnapshot.CurrentSchemaVersion,
            "snapshot-session",
            DateTimeOffset.UtcNow,
            Path.GetTempPath(),
            OpenCodeSessionState.Ready,
            OpenCodeSessionState.Ready,
            "Ready",
            null,
            [
                new OpenCodeMessage(
                    "msg-001",
                    OpenCodeMessageRole.User,
                    DateTimeOffset.UtcNow.AddMinutes(-3),
                    [new OpenCodeTextMessagePart("visible restored prompt")],
                    new OpenCodeMessageMetadata(null, null),
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage(
                    "msg-002",
                    OpenCodeMessageRole.Assistant,
                    DateTimeOffset.UtcNow.AddMinutes(-2),
                    [new OpenCodeTextMessagePart("visible restored answer")],
                    new OpenCodeMessageMetadata(null, null),
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage(
                    "msg-003",
                    OpenCodeMessageRole.User,
                    DateTimeOffset.UtcNow.AddMinutes(-1),
                    [new OpenCodeTextMessagePart("reverted restored prompt")],
                    new OpenCodeMessageMetadata(null, null),
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
            ],
            Array.Empty<OpenCodeToolActivity>(),
            OpenCodeSessionCapabilities.Empty,
            null,
            null,
            null,
            null,
            null,
            Array.Empty<OpenCodeSnapshotCheckpointReference>(),
            Array.Empty<OpenCodeSnapshotNotice>());

        var error = await Assert.ThrowsAsync<InvalidDataException>(() =>
            ((IOpenCodeSnapshotSession)session).ImportSnapshotAsync(snapshot));

        Assert.Contains("Body-free", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(session.Messages);
        Assert.Null(server.LastRuntimeActionPath);
    }

    [Fact]
    public async Task ImportSnapshotRejectsEmbeddedWorkBoundariesAndTranscript()
    {
        using var server = new FakeOpenCodeServer();
        server.DisableTurnsRoute();
        await using var session = await server.CreateSessionAsync(createSessionOnStart: false);
        var snapshot = new OpenCodeSessionSnapshot(
            OpenCodeSessionSnapshot.CurrentSchemaVersion,
            "snapshot-session",
            DateTimeOffset.UtcNow,
            Path.GetTempPath(),
            OpenCodeSessionState.Ready,
            OpenCodeSessionState.Ready,
            "Ready",
            null,
            [
                new OpenCodeMessage(
                    "msg-start",
                    OpenCodeMessageRole.User,
                    DateTimeOffset.UtcNow.AddMinutes(-2),
                    [new OpenCodeTextMessagePart("restored prompt")],
                    new OpenCodeMessageMetadata(null, null),
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage(
                    "msg-hidden",
                    OpenCodeMessageRole.Assistant,
                    DateTimeOffset.UtcNow.AddMinutes(-1),
                    [new OpenCodeTextMessagePart("restored hidden work")],
                    new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-start", FinishReason = "tool-calls" },
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage(
                    "msg-final",
                    OpenCodeMessageRole.Assistant,
                    DateTimeOffset.UtcNow,
                    [new OpenCodeTextMessagePart("restored final")],
                    new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-start", FinishReason = "stop" },
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
            ],
            Array.Empty<OpenCodeToolActivity>(),
            OpenCodeSessionCapabilities.Empty with
            {
                SupportsVisibleContextHistory = true,
                VisibleContextHistoryRouteState = OpenCodeRuntimeRouteSupport.Supported,
                SupportsAuthoritativeWorkBoundaries = true,
                AuthoritativeWorkBoundariesRouteState = OpenCodeRuntimeRouteSupport.Supported,
            },
            null,
            null,
            null,
            null,
            null,
            Array.Empty<OpenCodeSnapshotCheckpointReference>(),
            Array.Empty<OpenCodeSnapshotNotice>())
        {
            WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary(
                    "turn:msg-start",
                    "msg-start",
                    ["msg-hidden"],
                    Array.Empty<string>(),
                    "msg-final",
                    OpenCodeTranscriptWorkBoundaryStatus.Complete),
            ],
        };

        var error = await Assert.ThrowsAsync<InvalidDataException>(() =>
            ((IOpenCodeSnapshotSession)session).ImportSnapshotAsync(snapshot));

        Assert.Contains("Body-free", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(session.Messages);
        Assert.Empty(session.WorkBoundaries);
    }

    [Fact]
    public async Task ImportSnapshotUsesCurrentUnsupportedCommandRoute()
    {
        using var server = new FakeOpenCodeServer();
        server.DisableCommandListRoute();
        await using var session = await server.CreateSessionAsync(createSessionOnStart: false);
        var snapshot = CreateReadySnapshot(OpenCodeSessionCapabilities.Empty);
        server.SetMessages(snapshot.SessionId, []);
        server.SetStatus(snapshot.SessionId, new { type = "idle" });
        server.SetTurnsPayload(snapshot.SessionId, new { turns = Array.Empty<object>() });

        await ((IOpenCodeSnapshotSession)session).ImportSnapshotAsync(snapshot);

        Assert.False(session.Capabilities.SupportsSlashCommands);
        Assert.Empty(session.Capabilities.AvailableCommands);
        var error = await Assert.ThrowsAsync<NotSupportedException>(() =>
            ((IOpenCodeCommandSession)session).ExecuteCommandAsync(new OpenCodeCommandInvocation("stale", "args")));
        Assert.Contains("does not expose slash command discovery", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Null(server.LastCommandBodyJson);
    }

    [Fact]
    public async Task ImportSnapshotUsesCurrentSlashCommandsWhenCommandListRouteSupported()
    {
        using var server = new FakeOpenCodeServer();
        server.SetCommandsPayload(new object[]
        {
            new { name = "fresh", description = "Current command", source = "command", hints = Array.Empty<string>() },
        });
        await using var session = await server.CreateSessionAsync(createSessionOnStart: false);
        var snapshot = CreateReadySnapshot(OpenCodeSessionCapabilities.Empty);
        server.SetMessages(snapshot.SessionId, []);
        server.SetStatus(snapshot.SessionId, new { type = "idle" });
        server.SetTurnsPayload(snapshot.SessionId, new { turns = Array.Empty<object>() });

        await ((IOpenCodeSnapshotSession)session).ImportSnapshotAsync(snapshot);

        Assert.True(session.Capabilities.SupportsSlashCommands);
        var command = Assert.Single(session.Capabilities.AvailableCommands);
        Assert.Equal("fresh", command.Name);
        Assert.DoesNotContain(session.Capabilities.AvailableCommands, item => item.Name == "stale");

        await Assert.ThrowsAsync<NotSupportedException>(() =>
            ((IOpenCodeCommandSession)session).ExecuteCommandAsync(new OpenCodeCommandInvocation("stale", "args")));
        Assert.Null(server.LastCommandBodyJson);
    }

    [Fact]
    public async Task ImportSnapshotRejectsEmbeddedCapabilitiesWithoutMutatingCurrentBootstrapFacts()
    {
        using var server = new FakeOpenCodeServer();
        server.SetProviderPayload(new
        {
            connected = new[] { "openai" },
            @default = new Dictionary<string, string> { ["openai"] = "gpt-current" },
            all = new object[]
            {
                new
                {
                    id = "openai",
                    name = "OpenAI",
                    models = new Dictionary<string, object>
                    {
                        ["gpt-current"] = new { id = "gpt-current", providerID = "openai", name = "GPT Current" },
                    },
                },
            },
        });
        server.SetAgentsPayload(new object[]
        {
            new { name = "build", description = "Build", mode = "primary", native = true },
        });
        server.SetCommandsPayload(new object[]
        {
            new { name = "fresh", description = "Current command", source = "command", hints = Array.Empty<string>() },
        });
        await using var session = await server.CreateSessionAsync(createSessionOnStart: false);
        var snapshot = new OpenCodeSessionSnapshot(
            OpenCodeSessionSnapshot.CurrentSchemaVersion,
            "snapshot-session",
            DateTimeOffset.UtcNow,
            Path.GetTempPath(),
            OpenCodeSessionState.Ready,
            OpenCodeSessionState.Ready,
            "Ready",
            null,
            [
                new OpenCodeMessage(
                    "msg-imported-user",
                    OpenCodeMessageRole.User,
                    DateTimeOffset.UtcNow,
                    [new OpenCodeTextMessagePart("restored prompt")],
                    new OpenCodeMessageMetadata(null, null),
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
            ],
            Array.Empty<OpenCodeToolActivity>(),
            OpenCodeSessionCapabilities.Empty with
            {
                SupportsModelSelection = true,
                AvailableModels = [new OpenCodeModelOption("stale-provider", "stale-model", "Stale model", Array.Empty<string>(), false)],
                CurrentModel = new OpenCodeModelSelection("stale-provider", "stale-model", "stale-variant"),
                AvailableVariants = ["stale-variant"],
                CurrentVariant = "stale-variant",
                SupportsAgentSelection = true,
                AvailableAgents = [new OpenCodeAgentOption("stale-agent", "Stale", OpenCodeAgentMode.Primary, false, false)],
                CurrentAgent = "stale-agent",
                SupportsSlashCommands = true,
                AvailableCommands = [new OpenCodeCommandOption("stale", "Snapshot-only command", OpenCodeCommandSource.RuntimeCommand)],
                SupportsRuntimeActions = true,
                RuntimeActions = [new OpenCodeRuntimeActionOption(OpenCodeRuntimeActionKind.Unshare, "Stale imported unshare")],
                SupportsTaskProgress = true,
                TaskProgressRouteState = OpenCodeRuntimeRouteSupport.Supported,
                TodoItems = [new OpenCodeTodoItem("stale todo", OpenCodeTodoStatus.InProgress, OpenCodeTodoPriority.High)],
                SupportsChildSessions = true,
                ChildSessions = [new OpenCodeSessionReference("stale-child", null, "Stale child", null, null, null, null, null)],
            },
            new OpenCodeModelSelection("stale-provider", "stale-model", "stale-variant"),
            "stale-variant",
            "stale-agent",
            null,
            null,
            Array.Empty<OpenCodeSnapshotCheckpointReference>(),
            Array.Empty<OpenCodeSnapshotNotice>());

        var error = await Assert.ThrowsAsync<InvalidDataException>(() =>
            ((IOpenCodeSnapshotSession)session).ImportSnapshotAsync(snapshot));

        Assert.Contains("Body-free", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(new OpenCodeModelSelection("openai", "gpt-current"), session.Capabilities.CurrentModel);
        Assert.Null(session.Capabilities.CurrentVariant);
        Assert.DoesNotContain(session.Capabilities.AvailableModels, model => model.ProviderId == "stale-provider");
        Assert.Equal("build", session.Capabilities.CurrentAgent);
        Assert.DoesNotContain(session.Capabilities.AvailableAgents, agent => agent.Name == "stale-agent");
        Assert.Equal("fresh", Assert.Single(session.Capabilities.AvailableCommands).Name);
        Assert.Empty(session.Capabilities.TodoItems);
        Assert.Empty(session.Capabilities.ChildSessions);
        Assert.DoesNotContain(session.Capabilities.RuntimeActions, action => action.DisplayName == "Stale imported unshare");
    }

    [Fact]
    public async Task ImportSnapshotRejectsInvalidEmbeddedWorkBoundariesWithTranscriptBody()
    {
        using var server = new FakeOpenCodeServer();
        server.DisableTurnsRoute();
        await using var session = await server.CreateSessionAsync(createSessionOnStart: false);
        var snapshot = new OpenCodeSessionSnapshot(
            OpenCodeSessionSnapshot.CurrentSchemaVersion,
            "snapshot-session",
            DateTimeOffset.UtcNow,
            Path.GetTempPath(),
            OpenCodeSessionState.Ready,
            OpenCodeSessionState.Ready,
            "Ready",
            null,
            [
                new OpenCodeMessage(
                    "msg-start",
                    OpenCodeMessageRole.User,
                    DateTimeOffset.UtcNow.AddMinutes(-2),
                    [new OpenCodeTextMessagePart("restored prompt")],
                    new OpenCodeMessageMetadata(null, null),
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage(
                    "msg-hidden",
                    OpenCodeMessageRole.Assistant,
                    DateTimeOffset.UtcNow.AddMinutes(-1),
                    [new OpenCodeTextMessagePart("restored hidden work")],
                    new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-start", FinishReason = "tool-calls" },
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
            ],
            Array.Empty<OpenCodeToolActivity>(),
            OpenCodeSessionCapabilities.Empty with
            {
                SupportsAuthoritativeWorkBoundaries = true,
                AuthoritativeWorkBoundariesRouteState = OpenCodeRuntimeRouteSupport.Supported,
            },
            null,
            null,
            null,
            null,
            null,
            Array.Empty<OpenCodeSnapshotCheckpointReference>(),
            Array.Empty<OpenCodeSnapshotNotice>())
        {
            WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary(
                    "turn:msg-start",
                    "msg-start",
                    ["msg-hidden"],
                    Array.Empty<string>(),
                    "msg-missing-final",
                    OpenCodeTranscriptWorkBoundaryStatus.Complete),
            ],
        };

        var error = await Assert.ThrowsAsync<InvalidDataException>(() =>
            ((IOpenCodeSnapshotSession)session).ImportSnapshotAsync(snapshot));

        Assert.Contains("Body-free", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(session.WorkBoundaries);
        Assert.Empty(session.Messages);
    }

    [Fact]
    public async Task FailedSubmitSetsErrorAndRefreshesBackToServerState()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var errorNotifications = 0;
        session.Changed += (_, args) =>
        {
            if (args.HasChange(OpenCodeSessionChangeKind.Error))
            {
                Interlocked.Increment(ref errorNotifications);
            }
        };

        server.FailNextPrompt();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => session.SubmitAsync("This should fail."));

        Assert.Contains("prompt failed", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("prompt failed", session.LastError, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(OpenCodeSessionState.Ready, session.State);
        Assert.True(errorNotifications > 0);
    }

    [Fact]
    public async Task ApprovalIgnoresCallerCancellationAfterPostAndAllowsLaterRequestIdReuse()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        server.SetPermissions(session.SessionId, [server.CreateApproval("perm-reused", "edit", "call-first", "msg-first")]);
        server.PushEvent("permission.asked", new { sessionID = session.SessionId });
        await WaitUntilAsync(() => session.PendingApproval?.RequestId == "perm-reused", TimeSpan.FromSeconds(3));
        var gate = server.DelayNextPermissionReplyRequest();
        using var cancellation = new CancellationTokenSource();
        var responseTask = session.RespondToApprovalAsync(
            new OpenCodeApprovalDecision("perm-reused", OpenCodeApprovalReply.Once),
            cancellation.Token);

        await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));
        cancellation.Cancel();
        gate.Release();
        await responseTask;

        Assert.Equal(1, server.PermissionReplyCount);
        Assert.Null(session.PendingApproval);
        server.SetPermissions(session.SessionId, [server.CreateApproval("perm-reused", "read", "call-second", "msg-second")]);
        server.PushEvent("permission.asked", new { sessionID = session.SessionId });
        await WaitUntilAsync(() => session.PendingApproval?.Permission == "read", TimeSpan.FromSeconds(3));
        await session.RespondToApprovalAsync(new OpenCodeApprovalDecision("perm-reused", OpenCodeApprovalReply.Once));
        Assert.Equal(2, server.PermissionReplyCount);
    }

    [Fact]
    public async Task ConcurrentApprovalResponsesHaveOnePostAndOneHistoryOwner()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        server.SetPermissions(session.SessionId, [server.CreateApproval("perm-concurrent", "edit", "call-concurrent", "msg-concurrent")]);
        server.PushEvent("permission.asked", new { sessionID = session.SessionId });
        await WaitUntilAsync(() => session.PendingApproval?.RequestId == "perm-concurrent", TimeSpan.FromSeconds(3));
        var gate = server.DelayNextPermissionReplyRequest();
        var first = session.RespondToApprovalAsync(new OpenCodeApprovalDecision("perm-concurrent", OpenCodeApprovalReply.Always));
        await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));

        var duplicateTask = session.RespondToApprovalAsync(new OpenCodeApprovalDecision("perm-concurrent", OpenCodeApprovalReply.Always));
        Assert.False(duplicateTask.IsCompleted);
        gate.Release();
        await first;
        await Assert.ThrowsAsync<InvalidOperationException>(() => duplicateTask);

        Assert.Equal(1, server.PermissionReplyCount);
        Assert.Single(((IOpenCodeApprovalHistorySession)session).ApprovalHistory);
    }

    [Fact]
    public async Task QuestionIgnoresCallerCancellationAfterPostAndAllowsLaterRequestIdReuse()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        server.SetQuestions(session.SessionId, [server.CreateSafeQuestion("question-reused")]);
        server.PushEvent("question.asked", new { sessionID = session.SessionId });
        await WaitUntilAsync(() => session.PendingQuestion?.RequestId == "question-reused", TimeSpan.FromSeconds(3));
        var gate = server.DelayNextQuestionReplyRequest();
        using var cancellation = new CancellationTokenSource();
        var responseTask = session.RespondToQuestionAsync(
            new OpenCodeQuestionResponse("question-reused", [["continue"]]),
            cancellation.Token);

        await gate.Started.WaitAsync(TimeSpan.FromSeconds(3));
        cancellation.Cancel();
        gate.Release();
        await responseTask;

        Assert.Equal(1, server.QuestionReplyCount);
        Assert.Null(session.PendingQuestion);
        server.SetQuestions(session.SessionId, [server.CreateSafeQuestion("question-reused")]);
        server.PushEvent("question.asked", new { sessionID = session.SessionId });
        await WaitUntilAsync(() => session.PendingQuestion?.RequestId == "question-reused", TimeSpan.FromSeconds(3));
        await session.RejectQuestionAsync("question-reused");
        Assert.Equal(2, server.QuestionReplyCount);
    }

    [Fact]
    public async Task FailedApprovalResponseKeepsPendingStateAfterRecoveryRefresh()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        server.SetPermissions(session.SessionId, [server.CreateApproval("perm-fail", "edit", "call-1", "msg-1")]);
        server.PushEvent("permission.asked", new
        {
            sessionID = session.SessionId,
        });

        await WaitUntilAsync(
            () => session.State == OpenCodeSessionState.WaitingForApproval && session.PendingApproval is not null,
            TimeSpan.FromSeconds(3));

        server.FailNextPermissionReply();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            session.RespondToApprovalAsync(new OpenCodeApprovalDecision("perm-fail", OpenCodeApprovalReply.Once)));

        Assert.Contains("permission reply failed", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("permission reply failed", session.LastError, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(OpenCodeSessionState.WaitingForApproval, session.State);
        Assert.NotNull(session.PendingApproval);
    }

    [Fact]
    public async Task ApprovalResponseSendsStringMessageWhenDecisionMessageIsMissing()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        server.SetPermissions(session.SessionId, [server.CreateApproval("perm-allow", "read", "call-1", "msg-1")]);
        server.PushEvent("permission.asked", new
        {
            sessionID = session.SessionId,
        });

        await WaitUntilAsync(
            () => session.State == OpenCodeSessionState.WaitingForApproval && session.PendingApproval is not null,
            TimeSpan.FromSeconds(3));

        await session.RespondToApprovalAsync(new OpenCodeApprovalDecision("perm-allow", OpenCodeApprovalReply.Once));

        Assert.NotNull(server.LastPermissionReplyBodyJson);
        using var document = JsonDocument.Parse(server.LastPermissionReplyBodyJson!);
        Assert.Equal("once", document.RootElement.GetProperty("reply").GetString());
        Assert.Equal(string.Empty, document.RootElement.GetProperty("message").GetString());
    }

    [Fact]
    public async Task ApprovalHistoryPersistsAcrossRuntimeRestartUnderStorageRoot()
    {
        var storageRoot = CreateTemporaryDirectory();
        try
        {
            using var server = new FakeOpenCodeServer();
            await using (var session = await server.CreateSessionAsync(
                             storageRoot: storageRoot,
                             persistenceOptions: new OpenCodePersistenceOptions { Enabled = true, AutosaveEnabled = false },
                             existingSessionId: server.SessionId,
                             restoreLatestAutosaveOnStart: false))
            {
                server.SetPermissions(session.SessionId, [server.CreateApproval("perm-persist", "edit", "call-persist", "msg-persist")]);
                server.PushEvent("permission.asked", new
                {
                    sessionID = session.SessionId,
                });

                await WaitUntilAsync(
                    () => session.State == OpenCodeSessionState.WaitingForApproval && session.PendingApproval is not null,
                    TimeSpan.FromSeconds(3));

                await session.RespondToApprovalAsync(new OpenCodeApprovalDecision("perm-persist", OpenCodeApprovalReply.Always, "operator accepted"));
                Assert.NotNull(server.LastPermissionReplyBodyJson);
                using var replyDocument = JsonDocument.Parse(server.LastPermissionReplyBodyJson!);
                Assert.Equal("once", replyDocument.RootElement.GetProperty("reply").GetString());

                var recorded = await ((IOpenCodeApprovalHistorySession)session).LoadApprovalHistoryAsync();
                var record = Assert.Single(recorded);
                Assert.Equal("perm-persist", record.RequestId);
                Assert.Equal(OpenCodeApprovalRecordStatus.AlwaysAllowed, record.Status);
                Assert.Equal(OpenCodeApprovalReply.Always, record.Reply);
                Assert.Equal("operator accepted", record.DecisionMessage);
                AssertNoPermissionReplyUsedAlways(server);
            }

            await using (var restarted = await server.CreateSessionAsync(
                             storageRoot: storageRoot,
                             persistenceOptions: new OpenCodePersistenceOptions { Enabled = true, AutosaveEnabled = false },
                             existingSessionId: server.SessionId,
                             restoreLatestAutosaveOnStart: false))
            {
                var records = await ((IOpenCodeApprovalHistorySession)restarted).LoadApprovalHistoryAsync();
                var record = Assert.Single(records);
                Assert.Equal("perm-persist", record.RequestId);
                Assert.Equal(OpenCodeApprovalRecordStatus.AlwaysAllowed, record.Status);
                Assert.Equal(OpenCodeApprovalReply.Always, record.Reply);
                Assert.Equal("edit", record.Permission);
                Assert.Equal(["**/*"], record.Patterns);
            }
        }
        finally
        {
            Directory.Delete(storageRoot, recursive: true);
        }
    }

    [Fact]
    public async Task RestartBaselineDoesNotAutoReplyFromPersistedApprovalHistory()
    {
        var storageRoot = CreateTemporaryDirectory();
        try
        {
            using var server = new FakeOpenCodeServer();
            await using (var session = await server.CreateSessionAsync(
                             storageRoot: storageRoot,
                             persistenceOptions: new OpenCodePersistenceOptions { Enabled = true, AutosaveEnabled = false },
                             existingSessionId: server.SessionId,
                             restoreLatestAutosaveOnStart: false))
            {
                server.SetPermissions(session.SessionId, [server.CreateApproval("perm-grant", "external_directory", "call-grant", "msg-grant")]);
                server.PushEvent("permission.asked", new
                {
                    sessionID = session.SessionId,
                });

                await WaitUntilAsync(
                    () => session.State == OpenCodeSessionState.WaitingForApproval && session.PendingApproval is not null,
                    TimeSpan.FromSeconds(3));

                await session.RespondToApprovalAsync(new OpenCodeApprovalDecision("perm-grant", OpenCodeApprovalReply.Always, "operator accepted"));
            }

            var replyCountBeforeRestart = server.PermissionReplyCount;
            server.SetPermissions(server.SessionId, [server.CreateApproval("perm-reuse", "external_directory", "call-reuse", "msg-reuse")]);

            await using (var restarted = await server.CreateSessionAsync(
                             storageRoot: storageRoot,
                             persistenceOptions: new OpenCodePersistenceOptions { Enabled = true, AutosaveEnabled = false },
                             existingSessionId: server.SessionId,
                             restoreLatestAutosaveOnStart: false))
            {
                await WaitUntilAsync(
                    () => restarted.PendingApproval?.RequestId == "perm-reuse",
                    TimeSpan.FromSeconds(3));

                Assert.Equal(replyCountBeforeRestart, server.PermissionReplyCount);
                var records = await ((IOpenCodeApprovalHistorySession)restarted).LoadApprovalHistoryAsync();
                Assert.DoesNotContain(records, record => record.RequestId == "perm-reuse");
                AssertNoPermissionReplyUsedAlways(server);
            }
        }
        finally
        {
            Directory.Delete(storageRoot, recursive: true);
        }
    }

    [Fact]
    public async Task ApprovalHistoryAlwaysGrantClearedByStartNewConversationBeforeRestart()
    {
        var storageRoot = CreateTemporaryDirectory();
        try
        {
            using var server = new FakeOpenCodeServer();
            await using (var session = await server.CreateSessionAsync(
                             storageRoot: storageRoot,
                             persistenceOptions: new OpenCodePersistenceOptions { Enabled = true, AutosaveEnabled = false },
                             existingSessionId: server.SessionId,
                             restoreLatestAutosaveOnStart: false))
            {
                server.SetPermissions(session.SessionId, [server.CreateApproval("perm-before-new", "edit", "call-before-new", "msg-before-new")]);
                server.PushEvent("permission.asked", new
                {
                    sessionID = session.SessionId,
                });

                await WaitUntilAsync(
                    () => session.PendingApproval?.RequestId == "perm-before-new",
                    TimeSpan.FromSeconds(3));

                await session.RespondToApprovalAsync(new OpenCodeApprovalDecision("perm-before-new", OpenCodeApprovalReply.Always, "operator accepted"));
                Assert.Single(await ((IOpenCodeApprovalHistorySession)session).LoadApprovalHistoryAsync());
                Assert.Single(GetApprovalHistoryFiles(storageRoot));

                await session.StartNewConversationAsync();

                Assert.Empty(((IOpenCodeApprovalHistorySession)session).ApprovalHistory);
                Assert.Empty(GetApprovalHistoryFiles(storageRoot));
            }

            var replyCountBeforeRestart = server.PermissionReplyCount;
            server.SetPermissions(server.SessionId, [server.CreateApproval("perm-after-new", "edit", "call-after-new", "msg-after-new")]);

            await using var restarted = await server.CreateSessionAsync(
                storageRoot: storageRoot,
                persistenceOptions: new OpenCodePersistenceOptions { Enabled = true, AutosaveEnabled = false },
                existingSessionId: server.SessionId,
                restoreLatestAutosaveOnStart: false);

            await WaitUntilAsync(
                () => restarted.PendingApproval?.RequestId == "perm-after-new",
                TimeSpan.FromSeconds(3));
            Assert.Equal(replyCountBeforeRestart, server.PermissionReplyCount);
        }
        finally
        {
            Directory.Delete(storageRoot, recursive: true);
        }
    }

    [Fact]
    public async Task ApprovalHistoryAlwaysGrantFailsClosedForDifferentPermissionAfterRestart()
    {
        var storageRoot = CreateTemporaryDirectory();
        try
        {
            using var server = new FakeOpenCodeServer();
            await SeedPersistedApprovalHistoryAsync(server, storageRoot, OpenCodeApprovalReply.Always, "edit");
            var replyCountBeforeRestart = server.PermissionReplyCount;
            server.SetPermissions(server.SessionId, [server.CreateApproval("perm-different-permission", "read")]);

            await using var restarted = await server.CreateSessionAsync(
                storageRoot: storageRoot,
                persistenceOptions: new OpenCodePersistenceOptions { Enabled = true, AutosaveEnabled = false },
                existingSessionId: server.SessionId,
                restoreLatestAutosaveOnStart: false);

            await WaitUntilAsync(
                () => restarted.PendingApproval?.RequestId == "perm-different-permission",
                TimeSpan.FromSeconds(3));
            Assert.Equal(replyCountBeforeRestart, server.PermissionReplyCount);
        }
        finally
        {
            Directory.Delete(storageRoot, recursive: true);
        }
    }

    [Fact]
    public async Task ApprovalHistoryAlwaysGrantFailsClosedForDifferentPatternsAfterRestart()
    {
        var storageRoot = CreateTemporaryDirectory();
        try
        {
            using var server = new FakeOpenCodeServer();
            await SeedPersistedApprovalHistoryAsync(server, storageRoot, OpenCodeApprovalReply.Always, "external_directory", ["**/*"]);
            var replyCountBeforeRestart = server.PermissionReplyCount;
            server.SetPermissions(server.SessionId, [server.CreateApproval("perm-different-pattern", "external_directory", patterns: ["/home/example"])]);

            await using var restarted = await server.CreateSessionAsync(
                storageRoot: storageRoot,
                persistenceOptions: new OpenCodePersistenceOptions { Enabled = true, AutosaveEnabled = false },
                existingSessionId: server.SessionId,
                restoreLatestAutosaveOnStart: false);

            await WaitUntilAsync(
                () => restarted.PendingApproval?.RequestId == "perm-different-pattern",
                TimeSpan.FromSeconds(3));
            Assert.Equal(replyCountBeforeRestart, server.PermissionReplyCount);
        }
        finally
        {
            Directory.Delete(storageRoot, recursive: true);
        }
    }

    [Theory]
    [InlineData(OpenCodeApprovalReply.Once)]
    [InlineData(OpenCodeApprovalReply.Reject)]
    public async Task ApprovalHistoryNonAlwaysRecordsFailClosedAfterRestart(OpenCodeApprovalReply seedReply)
    {
        var storageRoot = CreateTemporaryDirectory();
        try
        {
            using var server = new FakeOpenCodeServer();
            await SeedPersistedApprovalHistoryAsync(server, storageRoot, seedReply, "edit");
            var replyCountBeforeRestart = server.PermissionReplyCount;
            server.SetPermissions(server.SessionId, [server.CreateApproval("perm-non-always", "edit")]);

            await using var restarted = await server.CreateSessionAsync(
                storageRoot: storageRoot,
                persistenceOptions: new OpenCodePersistenceOptions { Enabled = true, AutosaveEnabled = false },
                existingSessionId: server.SessionId,
                restoreLatestAutosaveOnStart: false);

            await WaitUntilAsync(
                () => restarted.PendingApproval?.RequestId == "perm-non-always",
                TimeSpan.FromSeconds(3));
            Assert.Equal(replyCountBeforeRestart, server.PermissionReplyCount);
        }
        finally
        {
            Directory.Delete(storageRoot, recursive: true);
        }
    }

    [Fact]
    public async Task ApprovalHistoryAlwaysGrantFailsClosedWhenPersistenceDisabledAfterRestart()
    {
        using var server = new FakeOpenCodeServer();
        await using (var session = await server.CreateSessionAsync(
                         persistenceOptions: OpenCodePersistenceOptions.Disabled,
                         existingSessionId: server.SessionId,
                         restoreLatestAutosaveOnStart: false))
        {
            server.SetPermissions(session.SessionId, [server.CreateApproval("perm-disabled-seed", "edit")]);
            server.PushEvent("permission.asked", new
            {
                sessionID = session.SessionId,
            });

            await WaitUntilAsync(
                () => session.PendingApproval?.RequestId == "perm-disabled-seed",
                TimeSpan.FromSeconds(3));

            await session.RespondToApprovalAsync(new OpenCodeApprovalDecision("perm-disabled-seed", OpenCodeApprovalReply.Always));
        }

        var replyCountBeforeRestart = server.PermissionReplyCount;
        server.SetPermissions(server.SessionId, [server.CreateApproval("perm-disabled-restart", "edit")]);

        await using var restarted = await server.CreateSessionAsync(
            persistenceOptions: OpenCodePersistenceOptions.Disabled,
            existingSessionId: server.SessionId,
            restoreLatestAutosaveOnStart: false);

        await WaitUntilAsync(
            () => restarted.PendingApproval?.RequestId == "perm-disabled-restart",
            TimeSpan.FromSeconds(3));
        Assert.Equal(replyCountBeforeRestart, server.PermissionReplyCount);
    }

    [Fact]
    public async Task ApprovalResponseFailsClosedWhenRequestIsNotPendingForActiveSession()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        server.SetPermissions(session.SessionId, [server.CreateApproval("perm-active", "read", "call-1", "msg-1")]);
        server.PushEvent("permission.asked", new
        {
            sessionID = session.SessionId,
        });

        await WaitUntilAsync(
            () => session.State == OpenCodeSessionState.WaitingForApproval && session.PendingApproval is not null,
            TimeSpan.FromSeconds(3));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            session.RespondToApprovalAsync(new OpenCodeApprovalDecision("perm-other", OpenCodeApprovalReply.Once)));

        Assert.Contains("not pending", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, server.PermissionReplyCount);
        Assert.Equal("perm-active", session.PendingApproval!.RequestId);
    }

    [Fact]
    public async Task QuestionResponseAndRejectFailClosedWhenRequestIsNotPendingForActiveSession()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        server.SetQuestions(session.SessionId, [server.CreateSafeQuestion("question-active")]);
        server.PushEvent("question.asked", new
        {
            sessionID = session.SessionId,
        });

        await WaitUntilAsync(
            () => session.State == OpenCodeSessionState.WaitingForApproval && session.PendingQuestion is not null,
            TimeSpan.FromSeconds(3));

        var replyError = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            session.RespondToQuestionAsync(new OpenCodeQuestionResponse("question-other", [["continue"]])));
        var rejectError = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            session.RejectQuestionAsync("question-other"));

        Assert.Contains("not pending", replyError.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("not pending", rejectError.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, server.QuestionReplyCount);
        Assert.Equal("question-active", session.PendingQuestion!.RequestId);
    }

    [Fact]
    public async Task BodyFreeSnapshotRoundTripReattachesExactSourceTranscript()
    {
        using var exportServer = new FakeOpenCodeServer();
        await using var exportSession = await exportServer.CreateSessionAsync();

        exportServer.SetMessages(exportSession.SessionId, [exportServer.CreateAssistantMessage("msg_ready", "READY")]);
        exportServer.PushEvent("message.updated", new
        {
            sessionID = exportSession.SessionId,
        });

        await WaitUntilAsync(
            () => exportSession.Messages.Any(message =>
                message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "READY")),
            TimeSpan.FromSeconds(3));

        var snapshot = await ((IOpenCodeSnapshotSession)exportSession).ExportSnapshotAsync();
        Assert.Empty(snapshot.Messages);

        using var importServer = new FakeOpenCodeServer();
        importServer.SetMessages(snapshot.SessionId, [importServer.CreateAssistantMessage("msg_ready", "READY")]);
        importServer.SetStatus(snapshot.SessionId, new { type = "idle" });
        importServer.SetTurnsPayload(snapshot.SessionId, new { turns = Array.Empty<object>() });
        await using var importSession = await importServer.CreateSessionAsync();
        await ((IOpenCodeSnapshotSession)importSession).ImportSnapshotAsync(snapshot);

        Assert.Equal(OpenCodeSessionState.Ready, importSession.State);
        Assert.Contains(importSession.Messages, message =>
            message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "READY"));
    }

    [Fact]
    public async Task ReasoningTimingSurvivesSessionSnapshotExportAndImport()
    {
        const long startedAt = 1_750_000_000_000;
        const long completedAt = startedAt + 13_700;
        using var exportServer = new FakeOpenCodeServer();
        exportServer.SetMessages(exportServer.SessionId,
        [
            exportServer.CreateReasoningMessage("msg-reasoning-snapshot", "snapshot reasoning", "msg-user", startedAt: startedAt, completedAt: completedAt),
        ]);
        await using var exportSession = await exportServer.CreateSessionAsync();
        await WaitUntilAsync(() => exportSession.Messages.Any(message => message.Id == "msg-reasoning-snapshot"), TimeSpan.FromSeconds(3));

        var snapshot = await ((IOpenCodeSnapshotSession)exportSession).ExportSnapshotAsync();
        Assert.Empty(snapshot.Messages);

        using var importServer = new FakeOpenCodeServer();
        importServer.SetMessages(snapshot.SessionId,
        [
            importServer.CreateReasoningMessage("msg-reasoning-snapshot", "snapshot reasoning", "msg-user", startedAt: startedAt, completedAt: completedAt),
        ]);
        importServer.SetStatus(snapshot.SessionId, new { type = "idle" });
        importServer.SetTurnsPayload(snapshot.SessionId, new { turns = Array.Empty<object>() });
        await using var importSession = await importServer.CreateSessionAsync();
        await ((IOpenCodeSnapshotSession)importSession).ImportSnapshotAsync(snapshot);

        var importedPart = importSession.Messages.Single(message => message.Id == "msg-reasoning-snapshot").Parts
            .OfType<OpenCodeReasoningMessagePart>().Single();
        Assert.Equal("snapshot reasoning", importedPart.Text);
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(startedAt), importedPart.StartedAt);
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(completedAt), importedPart.CompletedAt);
    }

    [Fact]
    public async Task InterruptedRunSnapshotsDowngradeToLastRecoverableBoundary()
    {
        using var exportServer = new FakeOpenCodeServer();
        await using var exportSession = await exportServer.CreateSessionAsync();

        exportServer.SetMessages(exportSession.SessionId, [exportServer.CreateAssistantMessage("msg_ready", "READY")]);
        exportServer.PushEvent("message.updated", new
        {
            sessionID = exportSession.SessionId,
        });

        await WaitUntilAsync(
            () => exportSession.Messages.Any(message =>
                message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "READY")),
            TimeSpan.FromSeconds(3));

        await exportSession.SubmitAsync("Reply with BUSY.");
        await WaitUntilAsync(() => exportSession.State == OpenCodeSessionState.Running, TimeSpan.FromSeconds(3));

        var snapshot = await ((IOpenCodeSnapshotSession)exportSession).ExportSnapshotAsync();

        Assert.Equal(OpenCodeSessionState.Running, snapshot.CapturedState);
        Assert.Equal(OpenCodeSessionState.Ready, snapshot.RestoredState);
        Assert.Contains(snapshot.RestoreNotices, notice => notice.Code == "running-downgraded");

        using var importServer = new FakeOpenCodeServer();
        importServer.SetMessages(snapshot.SessionId, [importServer.CreateAssistantMessage("msg_ready", "READY")]);
        importServer.SetStatus(snapshot.SessionId, new { type = "idle" });
        importServer.SetTurnsPayload(snapshot.SessionId, new { turns = Array.Empty<object>() });
        await using var importSession = await importServer.CreateSessionAsync();
        await ((IOpenCodeSnapshotSession)importSession).ImportSnapshotAsync(snapshot);

        Assert.Equal(OpenCodeSessionState.Ready, importSession.State);
        Assert.Contains(importSession.Messages, message =>
            message.Role == OpenCodeMessageRole.System
            && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text.Contains("last recoverable stable boundary", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task AutosaveDisabledMeansNoAutomaticWrites()
    {
        var storageRoot = CreateTemporaryDirectory();

        try
        {
            using var server = new FakeOpenCodeServer();
            await using var session = await server.CreateSessionAsync(
                storageRoot: storageRoot,
                persistenceOptions: new OpenCodePersistenceOptions
                {
                    Enabled = true,
                    AutosaveEnabled = false,
                    MaxAutosaveSnapshots = 4,
                });

            server.SetMessages(session.SessionId, [server.CreateAssistantMessage("msg_ready", "READY")]);
            server.PushEvent("message.updated", new
            {
                sessionID = session.SessionId,
            });

            await WaitUntilAsync(
                () => session.Messages.Any(message =>
                    message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "READY")),
                TimeSpan.FromSeconds(3));
            await Task.Delay(200);

            Assert.Empty(GetSnapshotFiles(storageRoot));
        }
        finally
        {
            Directory.Delete(storageRoot, recursive: true);
        }
    }

    [Fact]
    public async Task AutosaveEnabledWritesAtRecoverableBoundariesOnly()
    {
        var storageRoot = CreateTemporaryDirectory();

        try
        {
            using var server = new FakeOpenCodeServer();
            await using var session = await server.CreateSessionAsync(
                storageRoot: storageRoot,
                persistenceOptions: new OpenCodePersistenceOptions
                {
                    Enabled = true,
                    AutosaveEnabled = true,
                    MaxAutosaveSnapshots = 4,
                });

            await WaitUntilAsync(() => GetSnapshotFiles(storageRoot).Length == 1, TimeSpan.FromSeconds(3));

            await session.SubmitAsync("Reply with READY.");
            await WaitUntilAsync(() => session.State == OpenCodeSessionState.Running, TimeSpan.FromSeconds(3));
            await Task.Delay(200);

            Assert.Single(GetSnapshotFiles(storageRoot));

            server.SetMessages(session.SessionId, [server.CreateAssistantMessage("msg_ready", "READY")]);
            server.SetStatus(session.SessionId, new
            {
                type = "idle",
            });
            server.PushEvent("message.updated", new
            {
                sessionID = session.SessionId,
            });

            await WaitUntilAsync(
                () => session.State == OpenCodeSessionState.Ready,
                TimeSpan.FromSeconds(3));
            Assert.Single(GetSnapshotFiles(storageRoot));
            Assert.Empty(Directory.GetFiles(storageRoot, "*.tmp", SearchOption.AllDirectories));
        }
        finally
        {
            Directory.Delete(storageRoot, recursive: true);
        }
    }

    [Fact]
    public async Task LatestAutosaveRestoresIntoFreshSessionFromStorageRoot()
    {
        var storageRoot = CreateTemporaryDirectory();

        try
        {
            string sourceSessionId;
            using (var exportServer = new FakeOpenCodeServer())
            {
                await using var exportSession = await exportServer.CreateSessionAsync(
                    storageRoot: storageRoot,
                    persistenceOptions: CreateEnabledPersistenceOptions(4));
                sourceSessionId = exportSession.SessionId;

                exportServer.SetMessages(exportSession.SessionId, [exportServer.CreateAssistantMessage("msg_ready", "READY")]);
                exportServer.PushEvent("message.updated", new
                {
                    sessionID = exportSession.SessionId,
                });

                await WaitUntilAsync(
                    () => exportSession.Messages.Any(message =>
                        message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "READY")),
                    TimeSpan.FromSeconds(3));
                await WaitUntilAsync(
                    () => GetSnapshotFiles(storageRoot).Length > 0,
                    TimeSpan.FromSeconds(3));
            }

            using var importServer = new FakeOpenCodeServer();
            importServer.SetMessages(sourceSessionId, [importServer.CreateAssistantMessage("msg_ready", "READY")]);
            importServer.SetStatus(sourceSessionId, new { type = "idle" });
            importServer.SetTurnsPayload(sourceSessionId, new { turns = Array.Empty<object>() });
            await using var importSession = await importServer.CreateSessionAsync(
                storageRoot: storageRoot,
                persistenceOptions: CreateEnabledPersistenceOptions(4));

            await WaitUntilAsync(
                () => importSession.Messages.Any(message =>
                    message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "READY")),
                TimeSpan.FromSeconds(3));

            Assert.Equal(OpenCodeSessionState.Ready, importSession.State);
        }
        finally
        {
            Directory.Delete(storageRoot, recursive: true);
        }
    }

    [Fact]
    public async Task StartupCanSkipLatestAutosaveRestoreWhileKeepingPersistenceEnabled()
    {
        var storageRoot = CreateTemporaryDirectory();

        try
        {
            string sourceSessionId;
            using (var exportServer = new FakeOpenCodeServer())
            {
                await using var exportSession = await exportServer.CreateSessionAsync(
                    storageRoot: storageRoot,
                    persistenceOptions: CreateEnabledPersistenceOptions(4));
                sourceSessionId = exportSession.SessionId;

                exportServer.SetMessages(exportSession.SessionId, [exportServer.CreateAssistantMessage("msg_ready", "READY")]);
                exportServer.PushEvent("message.updated", new
                {
                    sessionID = exportSession.SessionId,
                });

                await WaitUntilAsync(
                    () => exportSession.Messages.Any(message =>
                        message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "READY")),
                    TimeSpan.FromSeconds(3));
            }

            using var importServer = new FakeOpenCodeServer();
            await using var importSession = await importServer.CreateSessionAsync(
                storageRoot: storageRoot,
                persistenceOptions: CreateEnabledPersistenceOptions(4),
                restoreLatestAutosaveOnStart: false);

            Assert.Empty(importSession.Messages);
            Assert.Equal(OpenCodeSessionState.Ready, importSession.State);
            Assert.True(importSession.Capabilities.SupportsSlashCommands);
        }
        finally
        {
            Directory.Delete(storageRoot, recursive: true);
        }
    }

    [Fact]
    public async Task CorruptedLatestAutosaveFallsBackToOlderValidSnapshot()
    {
        var storageRoot = CreateTemporaryDirectory();

        try
        {
            string sourceSessionId;
            using (var exportServer = new FakeOpenCodeServer())
            {
                await using var exportSession = await exportServer.CreateSessionAsync(
                    storageRoot: storageRoot,
                    persistenceOptions: CreateEnabledPersistenceOptions(4));
                sourceSessionId = exportSession.SessionId;

                exportServer.SetMessages(exportSession.SessionId, [exportServer.CreateAssistantMessage("msg_ready", "READY")]);
                exportServer.PushEvent("message.updated", new
                {
                    sessionID = exportSession.SessionId,
                });

                await WaitUntilAsync(
                    () => exportSession.Messages.Any(message =>
                        message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "READY")),
                    TimeSpan.FromSeconds(3));
                await WaitUntilAsync(() => GetSnapshotFiles(storageRoot).Length >= 1, TimeSpan.FromSeconds(3));
            }

            var latestValidSnapshot = GetSnapshotFiles(storageRoot)
                .OrderByDescending(path => Path.GetFileName(path), StringComparer.Ordinal)
                .First();
            var corruptedPath = Path.Combine(
                Path.GetDirectoryName(latestValidSnapshot)!,
                "snapshot-99991231T2359599999999Z.json");
            await File.WriteAllTextAsync(corruptedPath, "{ definitely-not-valid-json");
            var tempPath = Path.Combine(
                Path.GetDirectoryName(latestValidSnapshot)!,
                "snapshot-99991231T2359599999999Z.json.tmp");
            await File.WriteAllTextAsync(tempPath, "{ invalid temp autosave should be ignored");

            using var importServer = new FakeOpenCodeServer();
            importServer.SetMessages(sourceSessionId, [importServer.CreateAssistantMessage("msg_ready", "READY")]);
            importServer.SetStatus(sourceSessionId, new { type = "idle" });
            importServer.SetTurnsPayload(sourceSessionId, new { turns = Array.Empty<object>() });
            await using var importSession = await importServer.CreateSessionAsync(
                storageRoot: storageRoot,
                persistenceOptions: CreateEnabledPersistenceOptions(4));

            await WaitUntilAsync(
                () => importSession.Messages.Any(message =>
                    message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "READY")),
                TimeSpan.FromSeconds(3));

            Assert.Equal(OpenCodeSessionState.Ready, importSession.State);
            Assert.True(File.Exists(tempPath));
        }
        finally
        {
            Directory.Delete(storageRoot, recursive: true);
        }
    }

    [Fact]
    public async Task LatestAutosaveSkipsMalformedAndUnsafeCurrentSchemaSnapshots()
    {
        var storageRoot = CreateTemporaryDirectory();

        try
        {
            string sourceSessionId;
            using (var exportServer = new FakeOpenCodeServer())
            {
                await using var exportSession = await exportServer.CreateSessionAsync(
                    storageRoot: storageRoot,
                    persistenceOptions: CreateEnabledPersistenceOptions(4));
                sourceSessionId = exportSession.SessionId;

                exportServer.SetMessages(exportSession.SessionId, [exportServer.CreateAssistantMessage("msg_ready", "READY")]);
                exportServer.PushEvent("message.updated", new
                {
                    sessionID = exportSession.SessionId,
                });

                await WaitUntilAsync(
                    () => exportSession.Messages.Any(message =>
                        message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "READY")),
                    TimeSpan.FromSeconds(3));
                await WaitUntilAsync(() => GetSnapshotFiles(storageRoot).Length >= 1, TimeSpan.FromSeconds(3));
            }

            var latestValidSnapshotPath = GetSnapshotFiles(storageRoot)
                .OrderByDescending(path => Path.GetFileName(path), StringComparer.Ordinal)
                .First();
            var directory = Path.GetDirectoryName(latestValidSnapshotPath)!;
            var malformed = CreateReadySnapshot(OpenCodeSessionCapabilities.Empty) with
            {
                RestoredState = OpenCodeSessionState.Running,
            };
            await File.WriteAllTextAsync(
                Path.Combine(directory, "snapshot-99991231T2359599999998Z.json"),
                JsonSerializer.Serialize(malformed));
            var unsafeSnapshot = CreateReadySnapshot(OpenCodeSessionCapabilities.Empty) with
            {
                LastError = "{\"Authorization\":\"Bearer SECRET_UNSAFE_AUTOSAVE\"}",
            };
            await File.WriteAllTextAsync(
                Path.Combine(directory, "snapshot-99991231T2359599999999Z.json"),
                JsonSerializer.Serialize(unsafeSnapshot));

            using var importServer = new FakeOpenCodeServer();
            importServer.SetMessages(sourceSessionId, [importServer.CreateAssistantMessage("msg_ready", "READY")]);
            importServer.SetStatus(sourceSessionId, new { type = "idle" });
            importServer.SetTurnsPayload(sourceSessionId, new { turns = Array.Empty<object>() });
            await using var importSession = await importServer.CreateSessionAsync(
                storageRoot: storageRoot,
                persistenceOptions: CreateEnabledPersistenceOptions(4));

            await WaitUntilAsync(
                () => importSession.Messages.Any(message =>
                    message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "READY")),
                TimeSpan.FromSeconds(3));

            Assert.Equal(OpenCodeSessionState.Ready, importSession.State);
            Assert.Null(importSession.LastError);
        }
        finally
        {
            Directory.Delete(storageRoot, recursive: true);
        }
    }

    [Fact]
    public async Task LatestAutosaveSkipsInvalidBodyFreeCurrentSchemaSnapshots()
    {
        var storageRoot = CreateTemporaryDirectory();

        try
        {
            string sourceSessionId;
            using (var exportServer = new FakeOpenCodeServer())
            {
                await using var exportSession = await exportServer.CreateSessionAsync(
                    storageRoot: storageRoot,
                    persistenceOptions: CreateEnabledPersistenceOptions(4));
                sourceSessionId = exportSession.SessionId;

                exportServer.SetMessages(exportSession.SessionId, [exportServer.CreateAssistantMessage("msg_ready", "READY")]);
                exportServer.PushEvent("message.updated", new
                {
                    sessionID = exportSession.SessionId,
                });

                await WaitUntilAsync(
                    () => exportSession.Messages.Any(message =>
                        message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "READY")),
                    TimeSpan.FromSeconds(3));
                await WaitUntilAsync(() => GetSnapshotFiles(storageRoot).Length >= 1, TimeSpan.FromSeconds(3));
            }

            var latestValidSnapshotPath = GetSnapshotFiles(storageRoot)
                .OrderByDescending(path => Path.GetFileName(path), StringComparer.Ordinal)
                .First();
            var directory = Path.GetDirectoryName(latestValidSnapshotPath)!;
            var invalidStateSnapshot = CreateReadySnapshot(OpenCodeSessionCapabilities.Empty) with
            {
                RestoredState = OpenCodeSessionState.Running,
            };
            await File.WriteAllTextAsync(
                Path.Combine(directory, "snapshot-99991231T2359599999998Z.json"),
                JsonSerializer.Serialize(invalidStateSnapshot));
            var missingGenerationSnapshot = CreateReadySnapshot(OpenCodeSessionCapabilities.Empty) with
            {
                SourceGeneration = null,
            };
            await File.WriteAllTextAsync(
                Path.Combine(directory, "snapshot-99991231T2359599999999Z.json"),
                JsonSerializer.Serialize(missingGenerationSnapshot));

            using var importServer = new FakeOpenCodeServer();
            importServer.SetMessages(sourceSessionId, [importServer.CreateAssistantMessage("msg_ready", "READY")]);
            importServer.SetStatus(sourceSessionId, new { type = "idle" });
            importServer.SetTurnsPayload(sourceSessionId, new { turns = Array.Empty<object>() });
            await using var importSession = await importServer.CreateSessionAsync(
                storageRoot: storageRoot,
                persistenceOptions: CreateEnabledPersistenceOptions(4));

            await WaitUntilAsync(
                () => importSession.Messages.Any(message =>
                    message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "READY")),
                TimeSpan.FromSeconds(3));

            Assert.Equal(OpenCodeSessionState.Ready, importSession.State);
        }
        finally
        {
            Directory.Delete(storageRoot, recursive: true);
        }
    }

    [Fact]
    public async Task PendingApprovalReattachesFromCurrentSourceFacts()
    {
        using var exportServer = new FakeOpenCodeServer();
        await using var exportSession = await exportServer.CreateSessionAsync();

        exportServer.SetPermissions(exportSession.SessionId, [exportServer.CreateApproval("perm-1", "bash", "call-1", "msg-1")]);
        exportServer.PushEvent("permission.asked", new
        {
            sessionID = exportSession.SessionId,
        });

        await WaitUntilAsync(
            () => exportSession.State == OpenCodeSessionState.WaitingForApproval && exportSession.PendingApproval is not null,
            TimeSpan.FromSeconds(3));

        var snapshot = await ((IOpenCodeSnapshotSession)exportSession).ExportSnapshotAsync();

        Assert.Equal(OpenCodeSessionState.Ready, snapshot.RestoredState);
        Assert.Null(snapshot.PendingApproval);

        await using var importSession = await exportServer.CreateSessionAsync(createSessionOnStart: false);
        await ((IOpenCodeSnapshotSession)importSession).ImportSnapshotAsync(snapshot);

        Assert.Equal(OpenCodeSessionState.WaitingForApproval, importSession.State);
        Assert.NotNull(importSession.PendingApproval);
        Assert.True(importSession.CanCancel);

        await importSession.RespondToApprovalAsync(new OpenCodeApprovalDecision(importSession.PendingApproval!.RequestId, OpenCodeApprovalReply.Once));

        Assert.Equal(OpenCodeSessionState.Ready, importSession.State);
        Assert.Null(importSession.PendingApproval);
        Assert.Equal(1, exportServer.PermissionReplyCount);
    }

    [Fact]
    public async Task PendingApprovalDowngradesWhenRestoreIsNotSafe()
    {
        using var exportServer = new FakeOpenCodeServer();
        await using var exportSession = await exportServer.CreateSessionAsync();

        exportServer.SetPermissions(exportSession.SessionId, [exportServer.CreateUnsafeApproval("perm-1")]);
        exportServer.PushEvent("permission.asked", new
        {
            sessionID = exportSession.SessionId,
        });

        await WaitUntilAsync(
            () => exportSession.State == OpenCodeSessionState.WaitingForApproval && exportSession.PendingApproval is not null,
            TimeSpan.FromSeconds(3));

        var snapshot = await ((IOpenCodeSnapshotSession)exportSession).ExportSnapshotAsync();

        Assert.Equal(OpenCodeSessionState.WaitingForApproval, snapshot.CapturedState);
        Assert.Equal(OpenCodeSessionState.Ready, snapshot.RestoredState);
        Assert.Null(snapshot.PendingApproval);
        Assert.Contains(snapshot.RestoreNotices, notice => notice.Code == "state-downgraded");
        exportServer.SetPermissions(snapshot.SessionId, []);

        await using var importSession = await exportServer.CreateSessionAsync(createSessionOnStart: false);
        await ((IOpenCodeSnapshotSession)importSession).ImportSnapshotAsync(snapshot);

        Assert.Equal(OpenCodeSessionState.Ready, importSession.State);
        Assert.Null(importSession.PendingApproval);
        Assert.Contains(importSession.Messages, message =>
            message.Role == OpenCodeMessageRole.System
            && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text.Contains("last recoverable stable boundary", StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public async Task PendingQuestionDowngradesWhenRestoreIsNotSafe()
    {
        using var exportServer = new FakeOpenCodeServer();
        await using var exportSession = await exportServer.CreateSessionAsync();

        exportServer.SetQuestions(exportSession.SessionId, [exportServer.CreateUnsafeQuestion("question-1")]);
        exportServer.PushEvent("question.asked", new
        {
            sessionID = exportSession.SessionId,
        });

        await WaitUntilAsync(
            () => exportSession.State == OpenCodeSessionState.WaitingForApproval && exportSession.PendingQuestion is not null,
            TimeSpan.FromSeconds(3));

        var snapshot = await ((IOpenCodeSnapshotSession)exportSession).ExportSnapshotAsync();

        Assert.Equal(OpenCodeSessionState.WaitingForApproval, snapshot.CapturedState);
        Assert.Equal(OpenCodeSessionState.Ready, snapshot.RestoredState);
        Assert.Null(snapshot.PendingQuestion);
        Assert.Contains(snapshot.RestoreNotices, notice => notice.Code == "state-downgraded");
        exportServer.SetQuestions(snapshot.SessionId, []);

        await using var importSession = await exportServer.CreateSessionAsync(createSessionOnStart: false);
        await ((IOpenCodeSnapshotSession)importSession).ImportSnapshotAsync(snapshot);

        Assert.Equal(OpenCodeSessionState.Ready, importSession.State);
        Assert.Null(importSession.PendingQuestion);
        Assert.Contains(importSession.Messages, message =>
            message.Role == OpenCodeMessageRole.System
            && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text.Contains("last recoverable stable boundary", StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public async Task PendingQuestionReattachesFromCurrentSourceFacts()
    {
        using var exportServer = new FakeOpenCodeServer();
        await using var exportSession = await exportServer.CreateSessionAsync();

        exportServer.SetQuestions(exportSession.SessionId, [exportServer.CreateSafeQuestion("question-1")]);
        exportServer.PushEvent("question.asked", new
        {
            sessionID = exportSession.SessionId,
        });

        await WaitUntilAsync(
            () => exportSession.State == OpenCodeSessionState.WaitingForApproval && exportSession.PendingQuestion is not null,
            TimeSpan.FromSeconds(3));

        var snapshot = await ((IOpenCodeSnapshotSession)exportSession).ExportSnapshotAsync();

        Assert.Equal(OpenCodeSessionState.Ready, snapshot.RestoredState);
        Assert.Null(snapshot.PendingQuestion);

        await using var importSession = await exportServer.CreateSessionAsync(createSessionOnStart: false);
        await ((IOpenCodeSnapshotSession)importSession).ImportSnapshotAsync(snapshot);

        Assert.Equal(OpenCodeSessionState.WaitingForApproval, importSession.State);
        Assert.NotNull(importSession.PendingQuestion);
        Assert.True(importSession.CanCancel);

        await importSession.RespondToQuestionAsync(new OpenCodeQuestionResponse(importSession.PendingQuestion!.RequestId, [["continue"]]));

        Assert.Equal(OpenCodeSessionState.Ready, importSession.State);
        Assert.Null(importSession.PendingQuestion);
        Assert.Equal(1, exportServer.QuestionReplyCount);
    }

    [Fact]
    public async Task MissingCheckpointReferencesDegradeGracefully()
    {
        using var exportServer = new FakeOpenCodeServer();
        await using var exportSession = await exportServer.CreateSessionAsync();

        var missingFile = Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}.txt");
        var snapshot = await ((IOpenCodeSnapshotSession)exportSession).ExportSnapshotAsync();
        snapshot = snapshot with
        {
            CheckpointReferences = snapshot.CheckpointReferences
                .Append(new OpenCodeSnapshotCheckpointReference(
                    OpenCodeSnapshotCheckpointKind.File,
                    missingFile,
                    false,
                    "msg_file"))
                .ToArray(),
        };

        using var importServer = new FakeOpenCodeServer();
        importServer.SetMessages(snapshot.SessionId, Array.Empty<object>());
        importServer.SetStatus(snapshot.SessionId, new { type = "idle" });
        importServer.SetTurnsPayload(snapshot.SessionId, new { turns = Array.Empty<object>() });
        await using var importSession = await importServer.CreateSessionAsync();
        await ((IOpenCodeSnapshotSession)importSession).ImportSnapshotAsync(snapshot);

        Assert.Equal(OpenCodeSessionState.Ready, importSession.State);
        Assert.Contains(importSession.Messages, message =>
            message.Role == OpenCodeMessageRole.System
            && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text.Contains("checkpoint reference", StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public async Task WorkspaceMismatchRejectsBeforeSourceAccess()
    {
        var exportWorkspace = CreateTemporaryDirectory();
        var importWorkspace = CreateTemporaryDirectory();

        try
        {
            using var exportServer = new FakeOpenCodeServer();
            await using var exportSession = await exportServer.CreateSessionAsync(workspacePath: exportWorkspace);

            exportServer.SetMessages(exportSession.SessionId, [exportServer.CreateFileMessage("msg_file", "notes.txt")]);
            exportServer.PushEvent("message.updated", new
            {
                sessionID = exportSession.SessionId,
            });

            await WaitUntilAsync(
                () => exportSession.Messages.Any(message => message.Parts.OfType<OpenCodeFileMessagePart>().Any()),
                TimeSpan.FromSeconds(3));

            var snapshot = await ((IOpenCodeSnapshotSession)exportSession).ExportSnapshotAsync();

            using var importServer = new FakeOpenCodeServer();
            await using var importSession = await importServer.CreateSessionAsync(
                workspacePath: importWorkspace,
                createSessionOnStart: false);
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                ((IOpenCodeSnapshotSession)importSession).ImportSnapshotAsync(snapshot));

            Assert.Contains("workspace", exception.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(0, importServer.CountRequests($"/session/{snapshot.SessionId}"));
            Assert.Empty(importSession.Messages);
        }
        finally
        {
            Directory.Delete(exportWorkspace, recursive: true);
            Directory.Delete(importWorkspace, recursive: true);
        }
    }

    [Fact]
    public async Task AutosaveRetentionKeepsLatestRecoverableSnapshotAcrossSessionDirectories()
    {
        var storageRoot = CreateTemporaryDirectory();
        var workspacePath = CreateTemporaryDirectory();

        try
        {
            string oldestSessionId;

            using (var firstServer = new FakeOpenCodeServer())
            {
                await using var firstSession = await firstServer.CreateSessionAsync(
                    workspacePath: workspacePath,
                    storageRoot: storageRoot,
                    persistenceOptions: CreateEnabledPersistenceOptions(2),
                    restoreLatestAutosaveOnStart: false);
                oldestSessionId = firstSession.SessionId;
                await WaitUntilAsync(() => GetSnapshotFiles(storageRoot).Length == 1, TimeSpan.FromSeconds(3));
            }

            using (var secondServer = new FakeOpenCodeServer())
            {
                await using var secondSession = await secondServer.CreateSessionAsync(
                    workspacePath: workspacePath,
                    storageRoot: storageRoot,
                    persistenceOptions: CreateEnabledPersistenceOptions(2),
                    restoreLatestAutosaveOnStart: false);
                await WaitUntilAsync(() => GetSnapshotFiles(storageRoot).Length == 2, TimeSpan.FromSeconds(3));
                Assert.NotEqual(oldestSessionId, secondSession.SessionId);
            }

            using (var thirdServer = new FakeOpenCodeServer())
            {
                await using var thirdSession = await thirdServer.CreateSessionAsync(
                    workspacePath: workspacePath,
                    storageRoot: storageRoot,
                    persistenceOptions: CreateEnabledPersistenceOptions(2),
                    restoreLatestAutosaveOnStart: false);
                await WaitUntilAsync(() => GetSnapshotFiles(storageRoot).Length == 3, TimeSpan.FromSeconds(3));
                Assert.NotEqual(oldestSessionId, thirdSession.SessionId);
            }

            Assert.True(Directory.Exists(GetSessionAutosaveDirectory(storageRoot, workspacePath, oldestSessionId)));
            Assert.Contains(GetSnapshotFiles(storageRoot), path => path.Contains(oldestSessionId, StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(storageRoot, recursive: true);
            Directory.Delete(workspacePath, recursive: true);
        }
    }

    [Fact]
    public async Task AutosaveRetentionPreservesLatestSnapshotPerSessionDirectoryWhenLimitIsLow()
    {
        var storageRoot = CreateTemporaryDirectory();
        var workspacePath = CreateTemporaryDirectory();

        try
        {
            var sessionIds = new List<string>();
            for (var index = 0; index < 3; index++)
            {
                using var server = new FakeOpenCodeServer();
                await using var session = await server.CreateSessionAsync(
                    workspacePath: workspacePath,
                    storageRoot: storageRoot,
                    persistenceOptions: CreateEnabledPersistenceOptions(1),
                    restoreLatestAutosaveOnStart: false);
                sessionIds.Add(session.SessionId);
                await WaitUntilAsync(
                    () => Directory.Exists(GetSessionAutosaveDirectory(storageRoot, workspacePath, session.SessionId)),
                    TimeSpan.FromSeconds(3));
            }

            foreach (var sessionId in sessionIds)
            {
                Assert.True(Directory.Exists(GetSessionAutosaveDirectory(storageRoot, workspacePath, sessionId)));
                Assert.Single(Directory.GetFiles(GetSessionAutosaveDirectory(storageRoot, workspacePath, sessionId), "snapshot-*.json"));
            }
        }
        finally
        {
            Directory.Delete(storageRoot, recursive: true);
            Directory.Delete(workspacePath, recursive: true);
        }
    }

    [Fact]
    public async Task UnsupportedSchemaVersionFailsClearly()
    {
        using var exportServer = new FakeOpenCodeServer();
        await using var exportSession = await exportServer.CreateSessionAsync();
        var snapshot = await ((IOpenCodeSnapshotSession)exportSession).ExportSnapshotAsync();

        using var importServer = new FakeOpenCodeServer();
        await using var importSession = await importServer.CreateSessionAsync();

        var exception = await Assert.ThrowsAsync<NotSupportedException>(() =>
            ((IOpenCodeSnapshotSession)importSession).ImportSnapshotAsync(snapshot with
            {
                SchemaVersion = OpenCodeSessionSnapshot.CurrentSchemaVersion + 1,
            }));

        Assert.Contains($"{OpenCodeSessionSnapshot.CurrentSchemaVersion + 1}", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InvalidSnapshotSchemaFailsBeforeCreatingUpstreamSession()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync(createSessionOnStart: false);
        var snapshot = CreateReadySnapshot(OpenCodeSessionCapabilities.Empty) with
        {
            SchemaVersion = OpenCodeSessionSnapshot.CurrentSchemaVersion + 1,
        };

        await Assert.ThrowsAsync<NotSupportedException>(() => ((IOpenCodeSnapshotSession)session).ImportSnapshotAsync(snapshot));

        Assert.Equal(0, server.CreateSessionRequestCount);
        Assert.Equal(OpenCodeSessionState.Ready, session.State);
        Assert.Empty(session.Messages);
    }

    [Fact]
    public async Task BodyBearingCurrentSchemaSnapshotFailsAtomicallyWithoutClearingRuntimeState()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var originalSessionId = session.SessionId;
        var originalCapabilities = session.Capabilities;
        var snapshot = CreateReadySnapshot(OpenCodeSessionCapabilities.Empty) with
        {
            Messages = null!,
            Capabilities = OpenCodeSessionCapabilities.Empty with
            {
                SupportsSlashCommands = true,
            },
        };

        var exception = await Assert.ThrowsAsync<InvalidDataException>(() => ((IOpenCodeSnapshotSession)session).ImportSnapshotAsync(snapshot));

        Assert.Contains("Body-free", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(originalSessionId, session.SessionId);
        Assert.Equal(originalCapabilities.SupportsSlashCommands, session.Capabilities.SupportsSlashCommands);
        Assert.Equal(originalCapabilities.AvailableCommands.Count, session.Capabilities.AvailableCommands.Count);
        Assert.Empty(session.Messages);
    }

    [Fact]
    public async Task SnapshotImportRejectsUnsafeOwnedMetadataBeforeMutatingRuntimeState()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync(createSessionOnStart: false);
        var snapshot = CreateReadySnapshot(OpenCodeSessionCapabilities.Empty with
        {
            AvailableCommands =
            [
                new OpenCodeCommandOption("review", "Authorization: Bearer SECRET_AUTH_TOKEN", OpenCodeCommandSource.RuntimeCommand),
            ],
            RuntimeActions =
            [
                new OpenCodeRuntimeActionOption(OpenCodeRuntimeActionKind.Share, "Share via http://127.0.0.1:40999/internal"),
            ],
            ChildSessions =
            [
                new OpenCodeSessionReference("ses-child", null, "processPath=/tmp/opencode-secret", null, null, null, null, null),
            ],
        }) with
        {
            LastError = "OPENCODE_SERVER_PASSWORD=SECRET_RUNTIME_PASSWORD",
            RestoreNotices = [new OpenCodeSnapshotNotice("unsafe", "apiKey=SECRET_PROVIDER_API_KEY")],
        };

        var exception = await Assert.ThrowsAsync<InvalidDataException>(() => ((IOpenCodeSnapshotSession)session).ImportSnapshotAsync(snapshot));

        Assert.Contains("credential-adjacent", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, server.CreateSessionRequestCount);
        Assert.Empty(session.Messages);
        Assert.Null(session.LastError);
    }

    [Theory]
    [InlineData("json-api-key-status")]
    [InlineData("json-authorization-command")]
    [InlineData("bare-loopback-runtime-action")]
    [InlineData("preferred-model")]
    [InlineData("preferred-agent")]
    [InlineData("current-model-and-variant")]
    [InlineData("available-variant")]
    [InlineData("agent-default-model")]
    [InlineData("todo-item")]
    [InlineData("child-reference")]
    [InlineData("message-model")]
    [InlineData("bracketed-ipv6-loopback-runtime-action")]
    [InlineData("bare-ipv6-loopback-runtime-action")]
    [InlineData("runtime-action-source-message-id")]
    public async Task SnapshotImportRejectsUnsafeSerializedOwnedMetadataFields(string unsafeField)
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync(createSessionOnStart: false);
        var snapshot = CreateUnsafeOwnedMetadataSnapshot(unsafeField);

        var exception = await Assert.ThrowsAsync<InvalidDataException>(() => ((IOpenCodeSnapshotSession)session).ImportSnapshotAsync(snapshot));

        Assert.Contains("credential-adjacent", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, server.CreateSessionRequestCount);
        Assert.Empty(session.Messages);
        Assert.Null(session.LastError);
    }

    [Fact]
    public async Task ImportedSnapshotChildSessionPartsAreRejectedAsBodyContent()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync(createSessionOnStart: false);
        var snapshot = CreateReadySnapshot(OpenCodeSessionCapabilities.Empty) with
        {
            Messages =
            [
                new OpenCodeMessage(
                    "msg-imported-child",
                    OpenCodeMessageRole.Assistant,
                    DateTimeOffset.UtcNow,
                    [new OpenCodeChildSessionMessagePart(new OpenCodeSessionReference("ses-imported-child", null, "Imported child", null, null, null, "msg-imported-child", null))],
                    new OpenCodeMessageMetadata(null, null),
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
            ],
        };

        var error = await Assert.ThrowsAsync<InvalidDataException>(() =>
            ((IOpenCodeSnapshotSession)session).ImportSnapshotAsync(snapshot));

        Assert.Contains("Body-free", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(session.Messages);
        Assert.Empty(session.Capabilities.ChildSessions);
    }

    [Fact]
    public async Task SnapshotExportAndAutosaveRemainBodyFreeAndRedactOwnedMetadata()
    {
        var storageRoot = CreateTemporaryDirectory();

        try
        {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync(
            storageRoot: storageRoot,
            persistenceOptions: CreateEnabledPersistenceOptions(4));
        var unsafeStatus = "Runtime failed at [::1]:40999 and ::1:40998 with Authorization: Basic SECRET_AUTH_VALUE and processPath=/tmp/opencode";
        SetPrivateField(session, "<LastError>k__BackingField", unsafeStatus);
        var setState = typeof(OpenCodeRuntimeSession).GetMethod("SetState", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(setState);
        setState!.Invoke(session, [OpenCodeSessionState.Ready, unsafeStatus]);

        server.SetMessages(session.SessionId,
        [
            new
            {
                info = new { id = "msg-tool", role = "assistant", time = new { created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() } },
                parts = new object[]
                {
                    new { type = "tool", callID = "call-1", tool = "bash", state = new { status = "completed", input = "echo SECRET_USER_TOOL_CONTENT", output = "SECRET_USER_TOOL_CONTENT" } },
                },
            },
            new
            {
                info = new
                {
                    id = "msg-metadata",
                    role = "assistant",
                    agent = "Authorization: Bearer SECRET_MESSAGE_AGENT",
                    parentID = "http://[::1]:40996/parent",
                    finish = "token=SECRET_MESSAGE_FINISH_TOKEN",
                    model = new
                    {
                        providerID = "provider",
                        modelID = "account=SECRET_MESSAGE_MODEL_ACCOUNT",
                        variant = "auth.json",
                    },
                    time = new { created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() },
                },
                parts = new object[]
                {
                    new
                    {
                        type = "text",
                        text = "safe transcript text",
                        metadata = new { token = "SECRET_TEXT_METADATA_TOKEN" },
                    },
                },
            },
        ]);
        server.PushEvent("message.updated", new { sessionID = session.SessionId });
        await WaitUntilAsync(() => session.Messages.Any(message => message.Parts.OfType<OpenCodeToolMessagePart>().Any()), TimeSpan.FromSeconds(3));

        SetPrivateField(session, "<Title>k__BackingField", "Title apiKey=SECRET_TITLE_API_KEY");
        SetPrivateField(session, "_preferredModel", new OpenCodeModelSelection("provider", "baseURL=https://secret.example.invalid", "token=SECRET_PREFERRED_VARIANT"));
        SetPrivateField(session, "_preferredAgent", "accountId=SECRET_PREFERRED_AGENT_ACCOUNT");
        SetPrivateField(session, "<Capabilities>k__BackingField", OpenCodeSessionCapabilities.Empty with
        {
            AvailableModels =
            [
                new OpenCodeModelOption("provider", "model", "clientSecret=SECRET_MODEL_DISPLAY", ["authToken=SECRET_MODEL_VARIANT"], SupportsReasoning: true)
                {
                    ProviderName = "Authorization: Bearer SECRET_PROVIDER_NAME",
                },
            ],
            CurrentModel = new OpenCodeModelSelection("provider", "model", "refreshToken=SECRET_CURRENT_MODEL_VARIANT"),
            AvailableVariants = ["accessToken=SECRET_AVAILABLE_VARIANT"],
            CurrentVariant = "orgId=SECRET_CURRENT_VARIANT_ORG",
            AvailableAgents =
            [
                new OpenCodeAgentOption("agent", "headers=SECRET_AGENT_DESCRIPTION", OpenCodeAgentMode.Primary, IsNative: true, IsHidden: false)
                {
                    Color = "config=SECRET_AGENT_COLOR",
                    DefaultModel = new OpenCodeModelSelection("headers=SECRET_AGENT_MODEL_PROVIDER", "model"),
                    DefaultVariant = "auth.json",
                },
            ],
            CurrentAgent = "account=SECRET_CURRENT_AGENT",
            AvailableCommands =
            [
                new OpenCodeCommandOption("review", "Authorization: Bearer SECRET_COMMAND_AUTH", OpenCodeCommandSource.RuntimeCommand)
                {
                    Agent = "token=SECRET_COMMAND_AGENT",
                    Model = "baseURL=https://command-secret.example.invalid",
                    Hints = ["clientSecret=SECRET_COMMAND_HINT"],
                    DisabledReason = "refreshToken=SECRET_COMMAND_DISABLED",
                },
            ],
            ChildSessions =
            [
                new OpenCodeSessionReference("ses-child", null, "processPath=/tmp/opencode-child", "apiKey=SECRET_CHILD_DESCRIPTION", "authToken=SECRET_CHILD_AGENT", new OpenCodeModelSelection("provider", "config=SECRET_CHILD_MODEL"), "Authorization: Bearer SECRET_CHILD_SOURCE", null),
            ],
            RuntimeActions =
            [
                new OpenCodeRuntimeActionOption(OpenCodeRuntimeActionKind.Share, "Share at 127.0.0.1:40997")
                {
                    Description = "headers=SECRET_ACTION_DESCRIPTION",
                    DisabledReason = "accountId=SECRET_ACTION_DISABLED",
                    ShareUri = new Uri("http://[::1]:40995/share"),
                },
            ],
            TodoItems =
            [
                new OpenCodeTodoItem("apiKey=SECRET_TODO_CONTENT", OpenCodeTodoStatus.Pending, OpenCodeTodoPriority.High)
                {
                    RawStatus = "token=SECRET_TODO_STATUS",
                    RawPriority = "refreshToken=SECRET_TODO_PRIORITY",
                },
            ],
        });

        var snapshot = await ((IOpenCodeSnapshotSession)session).ExportSnapshotAsync();
        Assert.Empty(snapshot.Messages);
        Assert.Empty(snapshot.ToolActivities);
        Assert.Same(OpenCodeSessionCapabilities.Empty, snapshot.Capabilities);
        await InvokeCaptureRecoverableBoundaryAsync(session, CancellationToken.None);

        var latestAutosave = GetSnapshotFiles(storageRoot)
            .OrderByDescending(path => Path.GetFileName(path), StringComparer.Ordinal)
            .First();
        var jsonArtifacts = new[]
        {
            JsonSerializer.Serialize(snapshot),
            await File.ReadAllTextAsync(latestAutosave),
        };

        foreach (var json in jsonArtifacts)
        {
            Assert.DoesNotContain("[::1]:40999", json, StringComparison.Ordinal);
            Assert.DoesNotContain("::1:40998", json, StringComparison.Ordinal);
            Assert.DoesNotContain("127.0.0.1:40997", json, StringComparison.Ordinal);
            Assert.DoesNotContain("SECRET_AUTH_VALUE", json, StringComparison.Ordinal);
            Assert.DoesNotContain("SECRET_TITLE_API_KEY", json, StringComparison.Ordinal);
            Assert.DoesNotContain("SECRET_PREFERRED_VARIANT", json, StringComparison.Ordinal);
            Assert.DoesNotContain("SECRET_PREFERRED_AGENT_ACCOUNT", json, StringComparison.Ordinal);
            Assert.DoesNotContain("SECRET_PROVIDER_NAME", json, StringComparison.Ordinal);
            Assert.DoesNotContain("SECRET_MODEL_DISPLAY", json, StringComparison.Ordinal);
            Assert.DoesNotContain("SECRET_MODEL_VARIANT", json, StringComparison.Ordinal);
            Assert.DoesNotContain("SECRET_CURRENT_MODEL_VARIANT", json, StringComparison.Ordinal);
            Assert.DoesNotContain("SECRET_CURRENT_AGENT", json, StringComparison.Ordinal);
            Assert.DoesNotContain("SECRET_COMMAND_AUTH", json, StringComparison.Ordinal);
            Assert.DoesNotContain("SECRET_CHILD_DESCRIPTION", json, StringComparison.Ordinal);
            Assert.DoesNotContain("SECRET_ACTION_DESCRIPTION", json, StringComparison.Ordinal);
            Assert.DoesNotContain("SECRET_TODO_CONTENT", json, StringComparison.Ordinal);
            Assert.DoesNotContain("SECRET_MESSAGE_AGENT", json, StringComparison.Ordinal);
            Assert.DoesNotContain("SECRET_MESSAGE_MODEL_ACCOUNT", json, StringComparison.Ordinal);
            Assert.DoesNotContain("SECRET_TEXT_METADATA_TOKEN", json, StringComparison.Ordinal);
            Assert.DoesNotContain("auth.json", json, StringComparison.Ordinal);
            Assert.DoesNotContain("/tmp/opencode", json, StringComparison.Ordinal);
            Assert.DoesNotContain("SECRET_USER_TOOL_CONTENT", json, StringComparison.Ordinal);
        }
        }
        finally
        {
            Directory.Delete(storageRoot, recursive: true);
        }
    }

    private static async Task WaitUntilAsync(Func<bool> predicate, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (predicate())
            {
                return;
            }

            await Task.Delay(50);
        }

        Assert.True(predicate(), "Condition was not met before the timeout elapsed.");
    }

    private static int CountUserMessagesWithText(OpenCodeRuntimeSession session, string text)
    {
        return session.Messages.Count(message => message.Role == OpenCodeMessageRole.User
            && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => string.Equals(part.Text, text, StringComparison.Ordinal)));
    }

    private static bool HasPendingPromptAliasDiagnostic(OpenCodeRuntimeSession session, string messageId, string action)
    {
        return session.ExportDiagnosticSnapshot().Events.Any(entry =>
            entry.Kind == "pending-prompt-alias"
            && entry.Action == action
            && entry.MessageId == messageId);
    }

    private static int CountSubmittedPromptRows(
        OpenCodeRuntimeSession session,
        string text,
        string optimisticMessageId,
        string authoritativeMessageId)
    {
        return session.Messages.Count(message => message.Role == OpenCodeMessageRole.User
            && (string.Equals(message.Id, optimisticMessageId, StringComparison.Ordinal)
                || string.Equals(message.Id, authoritativeMessageId, StringComparison.Ordinal)
                || message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => string.Equals(part.Text, text, StringComparison.Ordinal))));
    }

    private static (int MatchingTextPartCount, string PlainTextSource) GetSubmittedPromptTextPartSnapshot(
        OpenCodeRuntimeSession session,
        string messageId,
        string text)
    {
        var message = session.Messages.FirstOrDefault(message => string.Equals(message.Id, messageId, StringComparison.Ordinal));
        if (message is null)
        {
            return (0, string.Empty);
        }

        var textParts = message.Parts.OfType<OpenCodeTextMessagePart>().ToArray();
        return (
            textParts.Count(part => string.Equals(part.Text, text, StringComparison.Ordinal)),
            string.Join(Environment.NewLine, textParts.Select(part => part.Text)));
    }

    private static SemaphoreSlim GetStateLock(OpenCodeRuntimeSession session)
    {
        var field = typeof(OpenCodeRuntimeSession).GetField(
            "_stateLock",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        var stateLock = Assert.IsType<SemaphoreSlim>(field!.GetValue(session));
        return stateLock;
    }


    private static int CountStructuredTextFileUserMessages(
        OpenCodeRuntimeSession session,
        string text,
        string fileTarget,
        string fileMimeType,
        string fileName)
    {
        return session.Messages.Count(message => message.Role == OpenCodeMessageRole.User
            && message.Parts.Count == 2
            && message.Parts[0] is OpenCodeTextMessagePart textPart
            && string.Equals(textPart.Text, text, StringComparison.Ordinal)
            && message.Parts[1] is OpenCodeFileMessagePart filePart
            && string.Equals(filePart.Target, fileTarget, StringComparison.Ordinal)
            && string.Equals(filePart.MimeType, fileMimeType, StringComparison.Ordinal)
            && string.Equals(filePart.FileName, fileName, StringComparison.Ordinal));
    }

    private static object CreateUserMessageWithoutParts(string id)
    {
        return new
        {
            info = new
            {
                id,
                role = "user",
                time = new
                {
                    created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                },
            },
            parts = Array.Empty<object>(),
        };
    }

    private static object CreateUserMessageWithTextPartId(string id, string text, string partId)
    {
        return new
        {
            info = new
            {
                id,
                role = "user",
                time = new
                {
                    created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                },
            },
            parts = new object[]
            {
                new
                {
                    id = partId,
                    type = "text",
                    text,
                },
            },
        };
    }

    private static object CreateAssistantMessageWithTextPartId(string id, string text, string partId)
    {
        return new
        {
            info = new
            {
                id,
                role = "assistant",
                time = new
                {
                    created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                },
            },
            parts = new object[]
            {
                new
                {
                    id = partId,
                    type = "text",
                    text,
                },
            },
        };
    }

    private static void PushUserMessageUpdatedWithoutParts(
        FakeOpenCodeServer server,
        string sessionId,
        string messageId)
    {
        server.PushEvent("message.updated", new
        {
            sessionID = sessionId,
            info = new
            {
                id = messageId,
                role = "user",
                time = new
                {
                    created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                },
            },
        });
    }

    private static void PushUserMessageEvents(
        FakeOpenCodeServer server,
        string sessionId,
        string messageId,
        string text,
        DateTimeOffset? createdAt = null)
    {
        server.PushEvent("message.updated", new
        {
            sessionID = sessionId,
            info = new
            {
                id = messageId,
                role = "user",
                time = new
                {
                    created = (createdAt ?? DateTimeOffset.UtcNow).ToUnixTimeMilliseconds(),
                },
            },
        });
        server.PushEvent("message.part.updated", new
        {
            sessionID = sessionId,
            part = new
            {
                id = "part-10",
                messageID = messageId,
                type = "text",
                text,
            },
        });
    }

    private static void PushStructuredTextFileUserMessageEvents(
        FakeOpenCodeServer server,
        string sessionId,
        string messageId,
        string text,
        string fileTarget,
        string fileMimeType,
        string fileName)
    {
        server.PushEvent("message.updated", new
        {
            sessionID = sessionId,
            info = new
            {
                id = messageId,
                role = "user",
                time = new
                {
                    created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                },
            },
        });
        server.PushEvent("message.part.updated", new
        {
            sessionID = sessionId,
            part = new
            {
                id = "part-10",
                messageID = messageId,
                type = "text",
                text,
            },
        });
        server.PushEvent("message.part.updated", new
        {
            sessionID = sessionId,
            part = new
            {
                id = "part-20",
                messageID = messageId,
                type = "file",
                url = fileTarget,
                mime = fileMimeType,
                filename = fileName,
            },
        });
    }

    private static async Task WaitUntilAfterPushingMessageUpdateAsync(
        FakeOpenCodeServer server,
        OpenCodeRuntimeSession session,
        Func<bool> predicate,
        TimeSpan timeout)
    {
        var completedRefreshes = session.ExportDiagnosticSnapshot().Refreshes.Count(entry => entry.Phase == "complete");
        server.PushEvent("message.updated", new { sessionID = session.SessionId });
        await WaitUntilAsync(
            () => session.ExportDiagnosticSnapshot().Refreshes.Count(entry => entry.Phase == "complete") > completedRefreshes,
            timeout);
        server.PushCurrentStatusEvent(session.SessionId);
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (predicate())
            {
                return;
            }

            await Task.Delay(50);
        }

        var recentEvents = string.Join(
            "; ",
            session.ExportDiagnosticSnapshot().Events.TakeLast(8).Select(entry => $"{entry.Kind}:{entry.Action}:{entry.MessageId}"));
        var messageIds = string.Join(",", session.Messages.Select(message => message.Id));
        Assert.True(
            predicate(),
            $"Condition was not met before the timeout elapsed. State={session.State}, StatusText={session.StatusText}, Capabilities.SupportsAuthoritativeWorkBoundaries={session.Capabilities.SupportsAuthoritativeWorkBoundaries}, WorkBoundaries={session.WorkBoundaries.Count}, Messages={session.Messages.Count}, MessageIds={messageIds}, LastError={session.LastError ?? "<none>"}, RecentEvents={recentEvents}.");
    }

    private static async Task AssertRuntimeBusyStatusForMessagesAsync(
        string expectedStatusText,
        Func<FakeOpenCodeServer, object[]> createMessages)
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();

        server.SetMessages(session.SessionId, createMessages(server));
        server.SetStatus(session.SessionId, new { type = "busy" });

        await WaitUntilAfterPushingMessageUpdateAsync(
            server,
            session,
            () => session.State is OpenCodeSessionState.Running or OpenCodeSessionState.WaitingForTool
                  && session.StatusText == expectedStatusText,
            TimeSpan.FromSeconds(10));
    }

    private static string? GetFirstTextPart(OpenCodeRuntimeSession session, string messageId)
    {
        return session.Messages
            .FirstOrDefault(message => message.Id == messageId)?
            .Parts
            .OfType<OpenCodeTextMessagePart>()
            .FirstOrDefault()?
            .Text;
    }

    private static string CreateTemporaryDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "OpenCodeAvalonia", "runtime-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private static void AssertNoPermissionReplyUsedAlways(FakeOpenCodeServer server)
    {
        foreach (var bodyJson in server.PermissionReplyBodyJsons)
        {
            using var document = JsonDocument.Parse(bodyJson);
            Assert.NotEqual("always", document.RootElement.GetProperty("reply").GetString());
        }
    }

    private static void AssertApprovalHistoryRecordSessionIds(string storageRoot, string expectedSessionId)
    {
        var file = Assert.Single(GetApprovalHistoryFiles(storageRoot));
        using var document = JsonDocument.Parse(File.ReadAllText(file));
        Assert.Equal(expectedSessionId, document.RootElement.GetProperty("sessionId").GetString());
        var records = document.RootElement.GetProperty("records").EnumerateArray().ToArray();
        Assert.NotEmpty(records);
        foreach (var record in records)
        {
            Assert.Equal(expectedSessionId, record.GetProperty("sessionId").GetString());
        }
    }

    private static async Task SeedPersistedApprovalHistoryAsync(
        FakeOpenCodeServer server,
        string storageRoot,
        OpenCodeApprovalReply reply,
        string permission,
        IReadOnlyList<string>? patterns = null)
    {
        await using var session = await server.CreateSessionAsync(
            storageRoot: storageRoot,
            persistenceOptions: new OpenCodePersistenceOptions { Enabled = true, AutosaveEnabled = false },
            existingSessionId: server.SessionId,
            restoreLatestAutosaveOnStart: false);
        server.SetPermissions(session.SessionId, [server.CreateApproval("perm-seed", permission, patterns: patterns)]);
        server.PushEvent("permission.asked", new
        {
            sessionID = session.SessionId,
        });

        await WaitUntilAsync(
            () => session.PendingApproval?.RequestId == "perm-seed",
            TimeSpan.FromSeconds(3));

        await session.RespondToApprovalAsync(new OpenCodeApprovalDecision("perm-seed", reply));
    }

    private static string[] GetSnapshotFiles(string storageRoot)
    {
        return Directory.Exists(storageRoot)
            ? Directory.GetFiles(storageRoot, "snapshot-*.json", SearchOption.AllDirectories)
            : Array.Empty<string>();
    }

    private static string[] GetRuntimeTerminalPromptRowFiles(string storageRoot)
    {
        return Directory.Exists(storageRoot)
            ? Directory.GetFiles(storageRoot, "terminal-rows.json", SearchOption.AllDirectories)
            : Array.Empty<string>();
    }

    private static string[] GetApprovalHistoryFiles(string storageRoot)
    {
        return Directory.Exists(storageRoot)
            ? Directory.GetFiles(storageRoot, "approval-history.json", SearchOption.AllDirectories)
            : Array.Empty<string>();
    }

    private static bool IsRuntimeTerminalPromptMessage(OpenCodeMessage message)
    {
        return TryGetRuntimeTerminalPromptMetadata(message, out _, out _);
    }

    private static bool IsRuntimeTerminalPromptMessage(OpenCodeMessage message, string expectedSource, string expectedPromptMessageId)
    {
        return TryGetRuntimeTerminalPromptMetadata(message, out var source, out var promptMessageId)
            && string.Equals(source, expectedSource, StringComparison.Ordinal)
            && string.Equals(promptMessageId, expectedPromptMessageId, StringComparison.Ordinal);
    }

    private static bool TryGetRuntimeTerminalPromptMetadata(OpenCodeMessage message, out string source, out string promptMessageId)
    {
        source = string.Empty;
        promptMessageId = string.Empty;
        if (message.Role != OpenCodeMessageRole.Assistant)
        {
            return false;
        }

        var textPart = message.Parts.OfType<OpenCodeTextMessagePart>().FirstOrDefault(part =>
            part.Metadata.TryGetValue("source", out var candidateSource)
            && (string.Equals(candidateSource, "opencodeavalonia_runtime_prompt_error", StringComparison.Ordinal)
                || string.Equals(candidateSource, "opencodeavalonia_runtime_prompt_interrupted", StringComparison.Ordinal)));
        if (textPart is null)
        {
            return false;
        }

        source = textPart.Metadata["source"];
        promptMessageId = textPart.Metadata.TryGetValue("prompt_message_id", out var value) ? value : string.Empty;
        return !string.IsNullOrWhiteSpace(promptMessageId);
    }

    private static async Task<string> PersistRuntimePromptErrorRowAsync(
        FakeOpenCodeServer server,
        string storageRoot,
        string promptText,
        string? workspacePath = null,
        Uri? serverEndpoint = null,
        string? serverWorkspacePath = null)
    {
        await using var session = await server.CreateSessionAsync(
            workspacePath: workspacePath,
            storageRoot: storageRoot,
            persistenceOptions: CreateTerminalRowPersistenceOptions(),
            restoreLatestAutosaveOnStart: false,
            serverEndpoint: serverEndpoint,
            serverWorkspacePath: serverWorkspacePath);
        await session.SubmitAsync(promptText);
        Assert.NotNull(server.LastPromptBodyJson);
        using var prompt = JsonDocument.Parse(server.LastPromptBodyJson!);
        var promptMessageId = prompt.RootElement.GetProperty("messageID").GetString();
        Assert.False(string.IsNullOrWhiteSpace(promptMessageId));
        server.SetMessages(session.SessionId, [server.CreateUserMessage(promptMessageId!, promptText)]);
        server.SetStatus(session.SessionId, new { type = "idle" });
        server.PushEvent("session.error", new
        {
            sessionID = session.SessionId,
            error = "Bad Request",
            detail = "The selected model is not supported. Authorization: Bearer SECRET_token api_key=SECRET_key",
        });

        await WaitUntilAsync(
            () => GetRuntimeTerminalPromptRowFiles(storageRoot).Length == 1,
            TimeSpan.FromSeconds(3));
        return promptMessageId!;
    }

    private static OpenCodeSessionSnapshot CreateReadySnapshot(OpenCodeSessionCapabilities capabilities)
    {
        return new OpenCodeSessionSnapshot(
            OpenCodeSessionSnapshot.CurrentSchemaVersion,
            "snapshot-session",
            DateTimeOffset.UtcNow,
            Path.GetTempPath(),
            OpenCodeSessionState.Ready,
            OpenCodeSessionState.Ready,
            "Ready",
            null,
            Array.Empty<OpenCodeMessage>(),
            Array.Empty<OpenCodeToolActivity>(),
            capabilities,
            null,
            null,
            null,
            null,
            null,
            Array.Empty<OpenCodeSnapshotCheckpointReference>(),
            Array.Empty<OpenCodeSnapshotNotice>())
        {
            SourceGeneration = "generation-1",
        };
    }

    private static object CreateAssistantMessageWithTaskParts(string messageId, string parentId, int taskCount)
    {
        return new
        {
            info = new
            {
                id = messageId,
                role = "assistant",
                parentID = parentId,
                agent = "assistant",
                time = new
                {
                    created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                },
                model = new
                {
                    providerID = "opencode",
                    modelID = "gpt-5-nano",
                },
            },
            parts = Enumerable.Range(1, taskCount)
                .Select(index => new
                {
                    id = $"part-task-{index.ToString(CultureInfo.InvariantCulture)}",
                    type = "tool",
                    callID = $"call-task-{index.ToString(CultureInfo.InvariantCulture)}",
                    tool = "task",
                    state = new
                    {
                        status = "running",
                        title = $"Running subagent {index.ToString(CultureInfo.InvariantCulture)}",
                        metadata = new
                        {
                            sessionId = $"child-live-{index.ToString(CultureInfo.InvariantCulture)}",
                        },
                    },
                })
                .ToArray(),
        };
    }

    private static object CreateAssistantMessageWithMixedTaskMetadataParts(string messageId, string parentId, string sessionId)
    {
        return new
        {
            info = new
            {
                id = messageId,
                role = "assistant",
                parentID = parentId,
                agent = "assistant",
                time = new
                {
                    created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                },
                model = new
                {
                    providerID = "opencode",
                    modelID = "gpt-5-nano",
                },
            },
            parts = new object[]
            {
                new
                {
                    id = "part-task-lower",
                    type = "tool",
                    callID = "call-task-lower",
                    tool = "task",
                    state = new
                    {
                        status = "running",
                        title = "Route-richer subagent lower",
                        metadata = new
                        {
                            sessionId = "child-lower",
                            parentSessionId = sessionId,
                            openai = new { itemId = "provider-row-lower" },
                        },
                    },
                },
                new
                {
                    id = "part-task-upper",
                    type = "tool",
                    callID = "call-task-upper",
                    tool = "task",
                    state = new
                    {
                        status = "running",
                        title = "Route-richer subagent upper",
                        input = new
                        {
                            task_id = "child-upper",
                        },
                        metadata = new
                        {
                            sessionID = "child-upper",
                            parentSessionID = sessionId,
                            childTurnMessageId = "child-turn-upper",
                            openai = new { itemId = "provider-row-upper" },
                        },
                    },
                },
            },
        };
    }

    private static object CreateAssistantMessageWithTerminalRouteTaskMetadata(string messageId, string parentId, string sessionId)
    {
        return new
        {
            info = new
            {
                id = messageId,
                role = "assistant",
                parentID = parentId,
                agent = "assistant",
                time = new
                {
                    created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                },
                model = new
                {
                    providerID = "opencode",
                    modelID = "gpt-5-nano",
                },
            },
            parts = new object[]
            {
                new
                {
                    id = "part-task-terminal",
                    type = "tool",
                    callID = "call-task-terminal",
                    tool = "task",
                    state = new
                    {
                        status = "running",
                        title = "Route stale running subagent",
                        input = new { prompt = "route stale prompt" },
                        output = "Route stale output",
                        metadata = new
                        {
                            sessionId = "child-terminal",
                            parentSessionId = sessionId,
                        },
                    },
                },
            },
        };
    }

    private static object CreateAssistantMessageWithUnsafeRouteTaskMetadata(string messageId, string parentId, string sessionId)
    {
        return new
        {
            info = new
            {
                id = messageId,
                role = "assistant",
                parentID = parentId,
                agent = "assistant",
                time = new
                {
                    created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                },
                model = new
                {
                    providerID = "opencode",
                    modelID = "gpt-5-nano",
                },
            },
            parts = new object[]
            {
                new
                {
                    id = "part-task-mismatch",
                    type = "tool",
                    callID = "call-task-mismatch",
                    tool = "task",
                    state = new
                    {
                        status = "running",
                        title = "Route mismatch stale running",
                        output = "Route mismatch stale output",
                        metadata = new
                        {
                            sessionId = "child-mismatch",
                            parentSessionId = "ses-other-parent",
                        },
                    },
                },
                new
                {
                    id = "part-task-self",
                    type = "tool",
                    callID = "call-task-self",
                    tool = "task",
                    state = new
                    {
                        status = "running",
                        title = "Route self stale running",
                        output = "Route self stale output",
                        metadata = new
                        {
                            sessionId,
                            parentSessionId = sessionId,
                        },
                    },
                },
            },
        };
    }

    private static void AssertTaskLifecycle(
        IReadOnlyList<OpenCodeChildTaskLifecycle> lifecycles,
        string parentSessionId,
        string sourceMessageId,
        string toolCallId,
        string childSessionId)
    {
        var lifecycle = Assert.Single(lifecycles.Where(item => string.Equals(item.ToolCallId, toolCallId, StringComparison.Ordinal)));
        Assert.Equal(parentSessionId, lifecycle.ParentSessionId);
        Assert.Equal(sourceMessageId, lifecycle.SourceMessageId);
        Assert.Equal(toolCallId, lifecycle.ToolCallId);
        Assert.Equal(childSessionId, lifecycle.ChildSession.SessionId);
        Assert.Equal(parentSessionId, lifecycle.ChildSession.ParentSessionId);
        Assert.Equal(sourceMessageId, lifecycle.ChildSession.SourceMessageId);
        Assert.Equal(toolCallId, lifecycle.ChildSession.SourceToolCallId);
        Assert.Equal(OpenCodeToolStatus.Running, lifecycle.Status);
    }

    private static void AssertChildSessionReference(
        IReadOnlyList<OpenCodeSessionReference> references,
        string parentSessionId,
        string sourceMessageId,
        string sourceToolCallId,
        string childSessionId)
    {
        var reference = Assert.Single(references.Where(item => string.Equals(item.SessionId, childSessionId, StringComparison.Ordinal)));
        Assert.Equal(parentSessionId, reference.ParentSessionId);
        Assert.Equal(sourceMessageId, reference.SourceMessageId);
        Assert.Equal(sourceToolCallId, reference.SourceToolCallId);
    }

    private static OpenCodeSessionSnapshot CreateUnsafeOwnedMetadataSnapshot(string unsafeField)
    {
        var snapshot = CreateReadySnapshot(OpenCodeSessionCapabilities.Empty);
        return unsafeField switch
        {
            "json-api-key-status" => snapshot with
            {
                StatusText = "{\"apiKey\":\"SECRET_JSON_API_KEY\"}",
            },
            "json-authorization-command" => snapshot with
            {
                Capabilities = OpenCodeSessionCapabilities.Empty with
                {
                    AvailableCommands = [new OpenCodeCommandOption("review", "{\"Authorization\":\"Bearer SECRET_JSON_AUTH\"}", OpenCodeCommandSource.RuntimeCommand)],
                },
            },
            "bare-loopback-runtime-action" => snapshot with
            {
                Capabilities = OpenCodeSessionCapabilities.Empty with
                {
                    RuntimeActions = [new OpenCodeRuntimeActionOption(OpenCodeRuntimeActionKind.Share, "Share at 127.0.0.1:40999")],
                },
            },
            "bracketed-ipv6-loopback-runtime-action" => snapshot with
            {
                Capabilities = OpenCodeSessionCapabilities.Empty with
                {
                    RuntimeActions = [new OpenCodeRuntimeActionOption(OpenCodeRuntimeActionKind.Share, "Share at [::1]:40999")],
                },
            },
            "bare-ipv6-loopback-runtime-action" => snapshot with
            {
                Capabilities = OpenCodeSessionCapabilities.Empty with
                {
                    RuntimeActions = [new OpenCodeRuntimeActionOption(OpenCodeRuntimeActionKind.Share, "Share at ::1:40999")],
                },
            },
            "runtime-action-source-message-id" => snapshot with
            {
                Capabilities = OpenCodeSessionCapabilities.Empty with
                {
                    RuntimeActions =
                    [
                        new OpenCodeRuntimeActionOption(OpenCodeRuntimeActionKind.Undo, "Undo")
                        {
                            SupportedSourceMessageIds = ["{\"Authorization\":\"Bearer SECRET_SOURCE_MESSAGE\"}"],
                        },
                    ],
                },
            },
            "preferred-model" => snapshot with
            {
                PreferredModel = new OpenCodeModelSelection("provider", "{\"baseURL\":\"https://secret.example.invalid\"}"),
                PreferredVariant = "{\"token\":\"SECRET_PREFERRED_VARIANT\"}",
            },
            "preferred-agent" => snapshot with
            {
                PreferredAgent = "{\"accountId\":\"SECRET_ACCOUNT\"}",
            },
            "current-model-and-variant" => snapshot with
            {
                Capabilities = OpenCodeSessionCapabilities.Empty with
                {
                    CurrentModel = new OpenCodeModelSelection("provider", "model", "{\"refreshToken\":\"SECRET_REFRESH\"}"),
                    CurrentVariant = "{\"accessToken\":\"SECRET_ACCESS\"}",
                    CurrentAgent = "{\"orgId\":\"SECRET_ORG\"}",
                },
            },
            "available-variant" => snapshot with
            {
                Capabilities = OpenCodeSessionCapabilities.Empty with
                {
                    AvailableModels = [new OpenCodeModelOption("provider", "model", "Model", ["{\"clientSecret\":\"SECRET_CLIENT\"}"], SupportsReasoning: false)],
                    AvailableVariants = ["{\"authToken\":\"SECRET_AUTH_TOKEN\"}"],
                },
            },
            "agent-default-model" => snapshot with
            {
                Capabilities = OpenCodeSessionCapabilities.Empty with
                {
                    AvailableAgents =
                    [
                        new OpenCodeAgentOption("build", "Build", OpenCodeAgentMode.Primary, IsNative: true, IsHidden: false)
                        {
                            DefaultModel = new OpenCodeModelSelection("{\"headers\":\"Authorization\"}", "model"),
                            DefaultVariant = "auth.json",
                        },
                    ],
                },
            },
            "todo-item" => snapshot with
            {
                Capabilities = OpenCodeSessionCapabilities.Empty with
                {
                    TodoItems = [new OpenCodeTodoItem("{\"apiKey\":\"SECRET_TODO\"}", OpenCodeTodoStatus.Pending, OpenCodeTodoPriority.High)],
                },
            },
            "child-reference" => snapshot with
            {
                Capabilities = OpenCodeSessionCapabilities.Empty with
                {
                    ChildSessions =
                    [
                        new OpenCodeSessionReference(
                            "ses-child",
                            null,
                            "Child",
                            null,
                            null,
                            new OpenCodeModelSelection("provider", "{\"config\":\"SECRET_CHILD_CONFIG\"}"),
                            "{\"Authorization\":\"Bearer SECRET_CHILD_SOURCE\"}",
                            null),
                    ],
                },
            },
            "message-model" => snapshot with
            {
                Messages =
                [
                    new OpenCodeMessage(
                        "msg-model",
                        OpenCodeMessageRole.Assistant,
                        DateTimeOffset.UtcNow,
                        [new OpenCodeTextMessagePart("safe transcript content")],
                        new OpenCodeMessageMetadata(new OpenCodeModelSelection("provider", "{\"account\":\"SECRET_MESSAGE_ACCOUNT\"}"), "assistant"),
                        Array.Empty<OpenCodeDiagnosticItem>(),
                        OpenCodeMessageActionAvailability.None),
                ],
            },
            _ => throw new ArgumentOutOfRangeException(nameof(unsafeField), unsafeField, null),
        };
    }

    private static OpenCodePersistenceOptions CreateEnabledPersistenceOptions(int maxSnapshots)
    {
        return new OpenCodePersistenceOptions
        {
            Enabled = true,
            AutosaveEnabled = true,
            MaxAutosaveSnapshots = maxSnapshots,
        };
    }

    private static OpenCodePersistenceOptions CreateTerminalRowPersistenceOptions()
    {
        return new OpenCodePersistenceOptions
        {
            Enabled = true,
            AutosaveEnabled = false,
            MaxAutosaveSnapshots = 1,
        };
    }

    private static string GetSessionAutosaveDirectory(string storageRoot, string workspacePath, string sessionId)
    {
        var normalizedWorkspace = Path.GetFullPath(workspacePath)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var workspaceHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalizedWorkspace))).ToLowerInvariant();
        return Path.Combine(storageRoot, ExpectedRuntimeAppDataDirectoryName, "stable-resume", workspaceHash, sessionId);
    }

    private static string ExpectedRuntimeAppDataDirectoryName => OperatingSystem.IsWindows()
        ? "OpenCodeAvalonia"
        : "opencodeavalonia";

    private static OpenCodeRuntimeSession CreateUninitializedSessionWithCredentials(
        OpenCodeSidecarConnectionCredentials credentials,
        HttpClient? client = null)
    {
        var session = new OpenCodeRuntimeSession(new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = Path.GetTempPath(),
            CreateSessionOnStart = false,
        }, client ?? new HttpClient());

        var credentialsField = typeof(OpenCodeRuntimeSession).GetField(
            "_sidecarCredentials",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(credentialsField);
        credentialsField!.SetValue(session, credentials);
        return session;
    }

    private static void InvokeRecordDiagnosticEvent(
        OpenCodeRuntimeSession session,
        string rawPayload,
        string eventType = "credential.leaked",
        bool? sessionMatched = true,
        string action = "received")
    {
        var method = typeof(OpenCodeRuntimeSession).GetMethod(
            "RecordDiagnosticEvent",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(method);
        method!.Invoke(session, new object?[]
        {
            "sse",
            eventType,
            sessionMatched,
            action,
            null,
            null,
            null,
            rawPayload,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
        });
    }

    private static void InvokeRecordDiagnosticRefresh(OpenCodeRuntimeSession session, string error)
    {
        var method = typeof(OpenCodeRuntimeSession).GetMethod(
            "RecordDiagnosticRefresh",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(method);
        method!.Invoke(session, new object?[]
        {
            "failed",
            OpenCodeSessionChangeKind.Transcript,
            0,
            0,
            0,
            0,
            "supported",
            error,
        });
    }

    private static void InvokeRecordDiagnosticTraceEvent(
        OpenCodeRuntimeSession session,
        string phase,
        string action,
        string? eventType = null,
        int? deltaLength = null,
        bool? applied = null)
    {
        var method = typeof(OpenCodeRuntimeSession).GetMethod(
            "RecordDiagnosticTraceEvent",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(method);
        var arguments = new object?[method!.GetParameters().Length];
        arguments[0] = phase;
        arguments[1] = action;
        arguments[2] = eventType;
        arguments[5] = deltaLength;
        arguments[6] = applied;
        method.Invoke(session, arguments);
    }

    private static void InvokeRecordDiagnosticSnapshotSseTextGrowth(OpenCodeRuntimeSession session, int assistantDelta, int reasoningDelta)
    {
        var method = typeof(OpenCodeRuntimeSession).GetMethod(
            "RecordDiagnosticSnapshotSseTextGrowth",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(method);
        method!.Invoke(session, new object?[] { "message.updated", assistantDelta, reasoningDelta });
    }

    private static void InvokeStartDiagnosticTraceWindow(OpenCodeRuntimeSession session, string trigger, string? correlationLabel = null)
    {
        if (correlationLabel is not null)
        {
            var field = typeof(OpenCodeRuntimeSession).GetField(
                "_diagnosticActiveCorrelationLabel",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(field);
            field!.SetValue(session, correlationLabel);
        }

        var method = typeof(OpenCodeRuntimeSession).GetMethod(
            "StartDiagnosticTraceWindow",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(method);
        method!.Invoke(session, new object?[] { trigger, null });
    }

    private static void InvokeRecordUpstreamStreamDiagnostics(OpenCodeRuntimeSession session, string correlationLabel, params object[] events)
    {
        InvokeRecordUpstreamStreamDiagnosticsSnapshot(session, correlationLabel, dropped: 0, overflow: false, stageSummaries: [], events);
    }

    private static void InvokeRecordUpstreamStreamDiagnosticsSnapshot(
        OpenCodeRuntimeSession session,
        string correlationLabel,
        int dropped,
        bool overflow,
        object[] stageSummaries,
        object[] events)
    {
        var method = typeof(OpenCodeRuntimeSession).GetMethod(
            "RecordUpstreamStreamDiagnostics",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(method);
        using var document = JsonDocument.Parse(JsonSerializer.Serialize(new
        {
            schema = "opencode.avalonia.stream.diagnostics.v1",
            enabled = true,
            dropped,
            overflow,
            droppedSummaries = 0,
            summaryOverflow = false,
            stageSummaries,
            events,
        }));
        method!.Invoke(session, new object?[] { document.RootElement, correlationLabel });
    }

    private static void InvokeUpdateDiagnosticProtocolProbeSnapshot(OpenCodeRuntimeSession session, OpenCodeStreamingProtocolProbeSnapshot snapshot)
    {
        var method = typeof(OpenCodeRuntimeSession).GetMethod(
            "UpdateDiagnosticProtocolProbeSnapshot",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(method);
        method!.Invoke(session, new object?[] { snapshot });
    }

    private static SemaphoreSlim GetRefreshLock(OpenCodeRuntimeSession session)
    {
        var field = typeof(OpenCodeRuntimeSession).GetField(
            "_refreshLock",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        return Assert.IsType<SemaphoreSlim>(field!.GetValue(session));
    }

    private static Task InvokeRefreshAllAsync(OpenCodeRuntimeSession session, OpenCodeSessionChangeKind kind, CancellationToken cancellationToken)
    {
        return InvokeRefreshAllAsync(session, kind, cancellationToken, "manual-refresh", direct: true);
    }

    private static int GetPendingLivePartCount(OpenCodeRuntimeSession session)
    {
        var method = typeof(OpenCodeRuntimeSession).GetMethod(
            "CountPendingLivePartIds",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(method);
        return Assert.IsType<int>(method!.Invoke(session, Array.Empty<object?>()));
    }

    private static Task InvokeRefreshAllAsync(
        OpenCodeRuntimeSession session,
        OpenCodeSessionChangeKind kind,
        CancellationToken cancellationToken,
        string source,
        bool direct)
    {
        var method = typeof(OpenCodeRuntimeSession).GetMethod(
            "RefreshAllAsync",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(method);
        return Assert.IsAssignableFrom<Task>(method!.Invoke(session, new object?[] { kind, cancellationToken, source, direct, 0L, null, 0, null, null, false, false, null }));
    }

    private static void InvokeClearActiveSessionState(OpenCodeRuntimeSession session)
    {
        var method = typeof(OpenCodeRuntimeSession).GetMethod(
            "ClearActiveSessionState",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(method);
        method!.Invoke(session, Array.Empty<object?>());
    }

    private static Task InvokeCaptureRecoverableBoundaryAsync(OpenCodeRuntimeSession session, CancellationToken cancellationToken)
    {
        var method = typeof(OpenCodeRuntimeSession).GetMethod(
            "CaptureRecoverableBoundaryAsync",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(method);
        return Assert.IsAssignableFrom<Task>(method!.Invoke(session, [cancellationToken]));
    }

    private static T? GetPrivateField<T>(OpenCodeRuntimeSession session, string fieldName)
    {
        var field = typeof(OpenCodeRuntimeSession).GetField(
            fieldName,
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        return (T?)field!.GetValue(session);
    }

    private static void SetPrivateField(OpenCodeRuntimeSession session, string fieldName, object? value)
    {
        var field = typeof(OpenCodeRuntimeSession).GetField(
            fieldName,
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        field!.SetValue(session, value);
    }

    private static void AssertMetadataCappedAndNormalized(string? value)
    {
        Assert.NotNull(value);
        Assert.True(value!.Length <= 128);
        Assert.DoesNotContain("\r", value, StringComparison.Ordinal);
        Assert.DoesNotContain("\n", value, StringComparison.Ordinal);
        Assert.DoesNotContain("\t", value, StringComparison.Ordinal);
    }

    private static void AssertRedactedCredentials(
        string value,
        OpenCodeSidecarConnectionCredentials credentials,
        string encodedAuthorization,
        string formAuthorization)
    {
        Assert.Contains("Basic <redacted>", value, StringComparison.Ordinal);
        Assert.Contains("Basic+<redacted>", value, StringComparison.Ordinal);
        Assert.Contains("<redacted>", value, StringComparison.Ordinal);
        Assert.DoesNotContain(credentials.Password, value, StringComparison.Ordinal);
        Assert.DoesNotContain(credentials.Authorization.ToString(), value, StringComparison.Ordinal);
        Assert.DoesNotContain(credentials.Authorization.Parameter!, value, StringComparison.Ordinal);
        Assert.DoesNotContain(encodedAuthorization, value, StringComparison.Ordinal);
        Assert.DoesNotContain(formAuthorization, value, StringComparison.Ordinal);
    }

    private static string LowercasePercentHex(string value)
    {
        return value
            .Replace("%2B", "%2b", StringComparison.Ordinal)
            .Replace("%2F", "%2f", StringComparison.Ordinal)
            .Replace("%3D", "%3d", StringComparison.Ordinal);
    }

    private static object CreateOpenAiRunTargetProviderPayload()
    {
        return new
        {
            connected = new[] { "openai" },
            @default = new Dictionary<string, string> { ["openai"] = "gpt-5.5-pro" },
            all = new object[]
            {
                new
                {
                    id = "openai",
                    name = "OpenAI",
                    models = new Dictionary<string, object>
                    {
                        ["gpt-5.5-pro"] = new
                        {
                            id = "gpt-5.5-pro",
                            providerID = "openai",
                            name = "GPT-5.5 Pro",
                            capabilities = new { reasoning = true, toolcall = true },
                            variants = new Dictionary<string, object> { ["high"] = new { } },
                        },
                        ["gpt-5.5"] = new
                        {
                            id = "gpt-5.5",
                            providerID = "openai",
                            name = "GPT-5.5",
                            capabilities = new { reasoning = true, toolcall = true },
                            variants = new Dictionary<string, object> { ["low"] = new { }, ["high"] = new { } },
                        },
                    },
                },
            },
        };
    }

    private static object CreateAssistantMessageWithRunTarget(string id, string agent, string providerId, string modelId, string? variant)
    {
        return new
        {
            info = new
            {
                id,
                role = "assistant",
                finish = "stop",
                agent,
                providerID = providerId,
                modelID = modelId,
                variant,
                time = new
                {
                    created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                },
            },
            parts = new object[]
            {
                new
                {
                    type = "text",
                    text = "done",
                },
            },
        };
    }

    private sealed class FixedResponseHandler(HttpResponseMessage response) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(response);
        }
    }

    private sealed class FakeOpenCodeServer : IDisposable
    {
        private readonly object _sync = new();
        private readonly Dictionary<string, JsonElement> _messagesBySession = new(StringComparer.Ordinal);
        private readonly Dictionary<string, JsonElement> _statusBySession = new(StringComparer.Ordinal);
        private readonly Dictionary<string, JsonElement> _permissionsBySession = new(StringComparer.Ordinal);
        private readonly Dictionary<string, JsonElement> _questionsBySession = new(StringComparer.Ordinal);
        private readonly Dictionary<string, JsonElement> _stagedContexts = new(StringComparer.Ordinal);
        private readonly Dictionary<string, JsonElement> _todosBySession = new(StringComparer.Ordinal);
        private readonly Dictionary<string, JsonElement> _turnsBySession = new(StringComparer.Ordinal);
        private readonly Dictionary<string, JsonElement> _transcriptDescriptorsBySession = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _rawTurnsBySession = new(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _requestCountsByPath = new(StringComparer.Ordinal);
        private readonly List<string> _requestPaths = [];
        private readonly List<string> _promptBodyJsons = [];
        private readonly List<string> _permissionReplyBodyJsons = [];
        private readonly List<SseStream> _eventStreams = [];
        private readonly List<string> _eventRequestPaths = [];
        private readonly FakeOpenCodeHttpHandler _handler;
        private JsonElement _providerPayload;
        private JsonElement _agentsPayload;
        private JsonElement _commandsPayload;
        private string? _providerRawJson;
        private string? _agentsRawJson;
        private string? _commandsRawJson;
        private JsonElement _sessionCatalogPayload;
        private JsonElement _childrenPayload;
        private JsonElement _compactedRangePayload;
        private readonly Dictionary<string, JsonElement> _compactedRangePayloadsByMarker = new(StringComparer.Ordinal);
        private string _sessionTitle = "New session - 2026-04-24T18:30:00.000Z";
        private string? _revertMessageId;
        private Uri? _shareUri;
        private int _eventConnectionCount;
        private int _createSessionRequestCount;
        private int _abortRequestCount;
        private int _permissionReplyCount;
        private int _questionReplyCount;
        private int _failNextPrompt;
        private int _failNextPermissionReply;
        private int _failNextRuntimeAction;
        private int _failTurnsRouteWithServerError;
        private int _failNextVisibleContextAppend;
        private int _returnMalformedVisibleContextAppendResponse;
        private bool _todoRouteSupported = true;
        private bool _turnsRouteSupported = true;
        private bool _providerRouteSupported = true;
        private bool _agentRouteSupported = true;
        private bool _stagedContextRouteSupported = true;
        private bool _visibleContextHistoryRouteSupported = true;
        private bool _compactionRecallRouteSupported = true;
        private bool _commandListRouteSupported = true;
        private bool _sessionCatalogRouteSupported = true;
        private bool _childrenRouteSupported = true;
        private bool _rejectFilteredEventStreams;
        private int _failNextProviderRoute;
        private int _failNextAgentRoute;
        private int _failNextCommandRoute;
        private DelayedResponseGate? _nextPromptGate;
        private DelayedResponseGate? _nextMessageRefreshGate;
        private DelayedResponseGate? _nextSessionInfoGate;
        private DelayedResponseGate? _nextTodoGate;
        private DelayedResponseGate? _nextStagedContextGate;
        private DelayedResponseGate? _nextPermissionReplyGate;
        private DelayedResponseGate? _nextQuestionReplyGate;
        private int _returnMismatchedStagedContextResponse;
        private string _sessionId = $"ses_{Guid.NewGuid():N}";
        private string? _nextSessionId;

        public FakeOpenCodeServer()
        {
            _handler = new FakeOpenCodeHttpHandler(this);
            SetStatus(SessionId, new { type = "idle" });
            SetMessages(SessionId, []);
            SetPermissions(SessionId, []);
            SetQuestions(SessionId, []);
            SetTodos(SessionId, []);
            SetTurnsPayload(SessionId, new { turns = Array.Empty<object>() });
            SetProviderPayload(new { all = Array.Empty<object>() });
            SetAgentsPayload(new object[]
            {
                new { name = "build", description = "Build", mode = "primary", native = true },
                new { name = "plan", description = "Plan", mode = "primary", native = true },
                new { name = "explore", description = "Explore", mode = "subagent", native = true },
            });
            SetCommandsPayload(new object[]
            {
                new { name = "init", description = "guided setup", source = "command", hints = Array.Empty<string>() },
                new { name = "review", description = "review changes", source = "command", subtask = true, hints = new[] { "$ARGUMENTS" } },
            });
            SetSessionCatalogPayload(Array.Empty<object>());
            SetChildrenPayload(Array.Empty<object>());
            SetCompactedRangePayload(new { messages = Array.Empty<object>() });
        }

        public string SessionId
        {
            get
            {
                lock (_sync)
                {
                    return _sessionId;
                }
            }
        }

        public IReadOnlyList<string> EventRequestPaths
        {
            get
            {
                lock (_sync)
                {
                    return _eventRequestPaths.ToArray();
                }
            }
        }

        public int PermissionReplyCount => Volatile.Read(ref _permissionReplyCount);

        public int QuestionReplyCount => Volatile.Read(ref _questionReplyCount);

        public string? LastPromptBodyJson { get; private set; }

        public IReadOnlyList<string> PromptBodyJsons
        {
            get
            {
                lock (_sync)
                {
                    return _promptBodyJsons.ToArray();
                }
            }
        }

        public string? LastPromptDiagnosticHeader { get; private set; }

        public string? LastStagedContextBodyJson { get; private set; }

        public string? LastVisibleContextBodyJson { get; private set; }

        public string? LastStagedContextClearPath { get; private set; }

        public string? LastCommandBodyJson { get; private set; }

        public string? LastShellBodyJson { get; private set; }

        public string? LastCreateSessionBodyJson { get; private set; }

        public int CreateSessionRequestCount => Volatile.Read(ref _createSessionRequestCount);

        public int AbortRequestCount => Volatile.Read(ref _abortRequestCount);

        public int CountRequests(string path)
        {
            lock (_sync)
            {
                var count = _requestCountsByPath.TryGetValue(path, out var directCount) ? directCount : 0;
                if (string.Equals(path, $"/session/{SessionId}/message", StringComparison.Ordinal)
                    && _requestCountsByPath.TryGetValue($"/session/{SessionId}/transcript_window", out var windowCount))
                {
                    count += windowCount;
                }

                return count;
            }
        }

        public IReadOnlyList<string> RequestPaths
        {
            get
            {
                lock (_sync)
                {
                    return _requestPaths.ToArray();
                }
            }
        }

        public string? LastRuntimeActionPath { get; private set; }

        public string? LastRuntimeActionMethod { get; private set; }

        public string? LastRuntimeActionBodyJson { get; private set; }

        public string? LastRuntimeActionDiagnosticHeader { get; private set; }

        public string? LastCompactedRangePathAndQuery { get; private set; }

        public string? LastPermissionReplyBodyJson { get; private set; }

        public IReadOnlyList<string> PermissionReplyBodyJsons
        {
            get
            {
                lock (_sync)
                {
                    return _permissionReplyBodyJsons.ToArray();
                }
            }
        }

        public void QueueNextSessionId(string sessionId)
        {
            lock (_sync)
            {
                _nextSessionId = sessionId;
            }
        }

        public void RejectFilteredEventStreams()
        {
            lock (_sync)
            {
                _rejectFilteredEventStreams = true;
            }
        }

        public void FailNextPrompt()
        {
            Interlocked.Exchange(ref _failNextPrompt, 1);
        }

        public DelayedResponseGate DelayNextPromptAsyncRequest()
        {
            var gate = new DelayedResponseGate();
            lock (_sync)
            {
                _nextPromptGate = gate;
            }

            return gate;
        }

        public DelayedResponseGate DelayNextMessageRefreshRequest()
        {
            var gate = new DelayedResponseGate();
            lock (_sync)
            {
                _nextMessageRefreshGate = gate;
            }

            return gate;
        }

        public DelayedResponseGate DelayNextSessionInfoRequest()
        {
            var gate = new DelayedResponseGate();
            lock (_sync)
            {
                _nextSessionInfoGate = gate;
            }

            return gate;
        }

        public DelayedResponseGate DelayNextTodoRequest()
        {
            var gate = new DelayedResponseGate();
            lock (_sync)
            {
                _nextTodoGate = gate;
            }

            return gate;
        }

        public DelayedResponseGate DelayNextStagedContextRequest()
        {
            var gate = new DelayedResponseGate();
            lock (_sync)
            {
                _nextStagedContextGate = gate;
            }

            return gate;
        }

        public DelayedResponseGate DelayNextPermissionReplyRequest()
        {
            var gate = new DelayedResponseGate();
            lock (_sync)
            {
                _nextPermissionReplyGate = gate;
            }

            return gate;
        }

        public DelayedResponseGate DelayNextQuestionReplyRequest()
        {
            var gate = new DelayedResponseGate();
            lock (_sync)
            {
                _nextQuestionReplyGate = gate;
            }

            return gate;
        }

        public void ReturnMismatchedStagedContextResponse()
        {
            Interlocked.Exchange(ref _returnMismatchedStagedContextResponse, 1);
        }

        public void FailNextPermissionReply()
        {
            Interlocked.Exchange(ref _failNextPermissionReply, 1);
        }

        public void FailNextRuntimeAction()
        {
            Interlocked.Exchange(ref _failNextRuntimeAction, 1);
        }

        public void FailNextVisibleContextAppend()
        {
            Interlocked.Exchange(ref _failNextVisibleContextAppend, 1);
        }

        public void ReturnMalformedVisibleContextAppendResponse()
        {
            Interlocked.Exchange(ref _returnMalformedVisibleContextAppendResponse, 1);
        }

        public async Task<OpenCodeRuntimeSession> CreateSessionAsync(
            string? workspacePath = null,
            string? storageRoot = null,
            OpenCodePersistenceOptions? persistenceOptions = null,
            string? sessionTitle = null,
            OpenCodeModelSelection? preferredModel = null,
            string? existingSessionId = null,
            bool createSessionOnStart = true,
            bool restoreLatestAutosaveOnStart = true,
            Uri? serverEndpoint = null,
            string? serverWorkspacePath = null,
            string? compactionIncidentDiagnosticsRoot = null)
        {
            var client = new HttpClient(_handler)
            {
                BaseAddress = new Uri("http://localhost"),
                Timeout = Timeout.InfiniteTimeSpan,
            };
            var session = new OpenCodeRuntimeSession(new OpenCodeRuntimeConfiguration
            {
                WorkspacePath = workspacePath ?? Path.GetTempPath(),
                SessionTitle = sessionTitle,
                PreferredModel = preferredModel,
                ExistingSessionId = existingSessionId,
                CreateSessionOnStart = createSessionOnStart,
                RestoreLatestAutosaveOnStart = restoreLatestAutosaveOnStart,
                ServerEndpoint = serverEndpoint,
                ServerWorkspacePath = serverWorkspacePath,
                CompactionIncidentDiagnosticsRoot = compactionIncidentDiagnosticsRoot,
            },
                client,
                storageRoot,
                persistenceOptions,
                httpClientFactory: endpoint => new HttpClient(_handler, disposeHandler: false)
                {
                    BaseAddress = endpoint,
                    Timeout = Timeout.InfiniteTimeSpan,
                });
            await session.InitializeAsync();
            if (!string.IsNullOrWhiteSpace(session.SessionId))
            {
                await WaitForEventConnectionsAsync(1, TimeSpan.FromSeconds(3));
            }

            return session;
        }

        public object CreateAssistantMessage(string id, string text, string? parentId = null, string? finish = null, DateTimeOffset? createdAt = null)
        {
            return new
            {
                info = new
                {
                    id,
                    role = "assistant",
                    parentID = parentId,
                    finish,
                    agent = "assistant",
                    time = new
                    {
                        created = (createdAt ?? DateTimeOffset.UtcNow).ToUnixTimeMilliseconds(),
                    },
                    model = new
                    {
                        providerID = "opencode",
                        modelID = "gpt-5-nano",
                    },
                },
                parts = new object[]
                {
                    new
                    {
                        type = "text",
                        text,
                    },
                },
            };
        }

        public object CreateReasoningSummaryMessage(string id, string parentId, string text, string reasoning)
        {
            var now = DateTimeOffset.UtcNow;
            return new
            {
                info = new
                {
                    id,
                    role = "assistant",
                    parentID = parentId,
                    summary = true,
                    finish = "stop",
                    agent = "assistant",
                    time = new { created = now.ToUnixTimeMilliseconds(), completed = now.ToUnixTimeMilliseconds() },
                    model = new { providerID = "opencode", modelID = "gpt-5-nano" },
                },
                parts = new object[]
                {
                    new
                    {
                        type = "reasoning",
                        text = reasoning,
                        time = new { start = now.AddSeconds(-1).ToUnixTimeMilliseconds(), end = now.ToUnixTimeMilliseconds() },
                    },
                    new { type = "text", text },
                },
            };
        }

        public object CreateReasoningMessage(
            string id,
            string text,
            string? parentId = null,
            string? finish = null,
            long? startedAt = null,
            long? completedAt = null)
        {
            return new
            {
                info = new
                {
                    id,
                    role = "assistant",
                    parentID = parentId,
                    finish,
                    agent = "assistant",
                    time = new
                    {
                        created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                    },
                    model = new
                    {
                        providerID = "opencode",
                        modelID = "gpt-5-nano",
                    },
                },
                parts = new object[]
                {
                    new
                    {
                        id = "0",
                        type = "reasoning",
                        text,
                        time = startedAt is null && completedAt is null
                            ? null
                            : new { start = startedAt, end = completedAt },
                    },
                },
            };
        }

        public object CreateUserMessage(string id, string text)
        {
            return new
            {
                info = new
                {
                    id,
                    role = "user",
                    time = new
                    {
                        created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                    },
                },
                parts = new object[]
                {
                    new
                    {
                        type = "text",
                        text,
                    },
                },
            };
        }

        public object CreateCompactionMessage(string id, string? markerId = null, string? tailStartId = null, bool overflow = false)
        {
            return new
            {
                info = new
                {
                    id,
                    role = "user",
                    time = new
                    {
                        created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                    },
                },
                parts = new object[]
                {
                    new
                    {
                        id = markerId,
                        type = "compaction",
                        auto = true,
                        overflow,
                        tail_start_id = tailStartId,
                    },
                },
            };
        }

        public object CreateSummaryMessage(string id, string text, string parentId, string? finishReason = "stop")
        {
            return new
            {
                info = new
                {
                    id,
                    role = "assistant",
                    parentID = parentId,
                    summary = true,
                    finish = finishReason,
                    agent = "assistant",
                    time = new
                    {
                        created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                    },
                },
                parts = new object[]
                {
                    new
                    {
                        type = "text",
                        text,
                    },
                },
            };
        }

        public object CreateSyntheticContinueMessage(string id)
        {
            return new
            {
                info = new
                {
                    id,
                    role = "user",
                    time = new
                    {
                        created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                    },
                },
                parts = new object[]
                {
                    new
                    {
                        type = "text",
                        text = "continue",
                        synthetic = true,
                        metadata = new
                        {
                            compaction_continue = true,
                        },
                    },
                },
            };
        }

        public object CreateReplayMessage(string id, string text, string sourceMessageId)
        {
            return new
            {
                info = new
                {
                    id,
                    role = "user",
                    time = new
                    {
                        created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                    },
                },
                parts = new object[]
                {
                    new
                    {
                        type = "text",
                        text,
                        metadata = new
                        {
                            compaction_replay = true,
                            compaction_replay_source_message_id = sourceMessageId,
                        },
                    },
                },
            };
        }

        public object CreateToolMessage(string id, string callId, string toolName, string status)
        {
            return new
            {
                info = new
                {
                    id,
                    role = "assistant",
                    time = new
                    {
                        created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                    },
                    model = new
                    {
                        providerID = "opencode",
                        modelID = "gpt-5-nano",
                    },
                },
                parts = new object[]
                {
                    new
                    {
                        id = $"{id}-part",
                        messageID = id,
                        sessionID = SessionId,
                        type = "tool",
                        callID = callId,
                        tool = toolName,
                        state = new
                        {
                            status,
                            title = toolName,
                            output = status == "completed" ? "done" : null,
                        },
                    },
                },
            };
        }

        public object CreateTaskMessage(
            string id,
            string callId,
            string childSessionId,
            string parentSessionId,
            string status = "running",
            string description = "Task",
            long? createdAtMilliseconds = null)
        {
            return new
            {
                info = new
                {
                    id,
                    role = "assistant",
                    agent = "assistant",
                    time = new
                    {
                        created = createdAtMilliseconds ?? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                    },
                    model = new
                    {
                        providerID = "opencode",
                        modelID = "gpt-5-nano",
                    },
                },
                parts = new object[]
                {
                    new
                    {
                        type = "tool",
                        callID = callId,
                        tool = "task",
                        state = new
                        {
                            status,
                            title = description,
                            input = new
                            {
                                description,
                                subagent_type = "general",
                            },
                            output = status == "completed" ? "done" : null,
                            metadata = new
                            {
                                sessionID = childSessionId,
                                parentSessionID = parentSessionId,
                                foreground = true,
                            },
                        },
                    },
                },
            };
        }

        public object CreateFileMessage(string id, string target)
        {
            return new
            {
                info = new
                {
                    id,
                    role = "assistant",
                    agent = "assistant",
                    time = new
                    {
                        created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                    },
                },
                parts = new object[]
                {
                    new
                    {
                        id = "part_file",
                        type = "file",
                        url = target,
                        mime = "text/plain",
                        filename = Path.GetFileName(target),
                    },
                },
            };
        }

        public object CreateApproval(
            string id,
            string permission,
            string? toolCallId = null,
            string? messageId = null,
            IReadOnlyList<string>? patterns = null,
            string? sessionId = null)
        {
            return new
            {
                id,
                sessionID = sessionId ?? SessionId,
                permission,
                patterns = patterns ?? ["**/*"],
                tool = new
                {
                    callID = toolCallId,
                    messageID = messageId,
                },
                metadata = new Dictionary<string, string>
                {
                    ["source"] = "test",
                },
            };
        }

        public object CreateUnsafeApproval(string id)
        {
            return new
            {
                id,
                sessionID = SessionId,
                permission = string.Empty,
                patterns = new[]
                {
                    "**/*",
                },
                tool = new
                {
                    callID = "call-1",
                    messageID = "msg-1",
                },
                metadata = new Dictionary<string, string>
                {
                    ["source"] = "test",
                },
            };
        }

        public object CreateSafeQuestion(string id, string? sessionId = null, string? toolCallId = null, string? messageId = null)
        {
            return new
            {
                id,
                sessionID = sessionId ?? SessionId,
                questions = new object[]
                {
                    new
                    {
                        header = "Continue",
                        question = "How should I continue?",
                        options = new[]
                        {
                            new
                            {
                                label = "continue",
                                description = "Proceed with the task",
                            },
                        },
                        multiple = false,
                        custom = false,
                    },
                },
                tool = new
                {
                    callID = toolCallId ?? "call-1",
                    messageID = messageId ?? "msg-1",
                },
            };
        }

        public object CreateUnsafeQuestion(string id)
        {
            return new
            {
                id,
                sessionID = SessionId,
                questions = new object[]
                {
                    new
                    {
                        header = "Question",
                        question = string.Empty,
                        options = Array.Empty<object>(),
                        multiple = false,
                        custom = false,
                    },
                },
                tool = new
                {
                    callID = "call-1",
                    messageID = "msg-1",
                },
            };
        }

        public void SetMessages(string sessionId, IReadOnlyList<object> messages)
        {
            lock (_sync)
            {
                _messagesBySession[sessionId] = SerializeToElement(messages);
            }
        }

        public OpenCodeCompactionArchiveDescriptor CreateArchiveDescriptor(
            string archiveId,
            string archiveRevision,
            string markerId,
            string? tailStartMessageId,
            string sourceMessageId,
            IReadOnlyList<object> messages)
        {
            var encoded = SerializeToElement(messages);
            var raw = encoded.GetRawText();
            var partCount = encoded.EnumerateArray().Sum(message =>
                message.TryGetProperty("parts", out var parts) && parts.ValueKind == JsonValueKind.Array
                    ? parts.GetArrayLength()
                    : 0);
            return new OpenCodeCompactionArchiveDescriptor(
                archiveId,
                archiveRevision,
                markerId,
                tailStartMessageId,
                sourceMessageId,
                $"summary-{archiveId}",
                "summary",
                encoded.GetArrayLength(),
                partCount,
                raw.Length,
                Encoding.UTF8.GetByteCount(raw));
        }

        public void SetTranscriptWindowDescriptors(params OpenCodeCompactionArchiveDescriptor[] descriptors)
        {
            lock (_sync)
            {
                var payload = descriptors.Select(descriptor => new
                {
                    archiveID = descriptor.ArchiveId,
                    archiveRevision = descriptor.ArchiveRevision,
                    markerID = descriptor.MarkerId,
                    tailStartID = descriptor.TailStartMessageId,
                    sourceMessageID = descriptor.SourceMessageId,
                    summaryMessageID = descriptor.SummaryMessageId,
                    summaryPreview = descriptor.SummaryPreview,
                    messageCount = descriptor.MessageCount,
                    partCount = descriptor.PartCount,
                    textUnits = descriptor.TextCodeUnits,
                    decodedBytes = descriptor.DecodedBytes,
                }).ToArray();
                _transcriptDescriptorsBySession[SessionId] = SerializeToElement(payload);
            }
        }

        private JsonElement GetTranscriptWindow(string sessionId)
        {
            lock (_sync)
            {
                var tail = _messagesBySession.TryGetValue(sessionId, out var messages)
                    ? messages.Clone()
                    : SerializeToElement(Array.Empty<object>());
                var descriptors = _transcriptDescriptorsBySession.TryGetValue(sessionId, out var configuredDescriptors)
                    ? configuredDescriptors.Clone()
                    : SerializeToElement(Array.Empty<object>());
                return BuildTranscriptWindowPayload(sessionId, tail, descriptors);
            }
        }

        private JsonElement BuildTranscriptWindowPayload(string sessionId, JsonElement tail, JsonElement descriptors)
        {
            var partCount = tail.ValueKind == JsonValueKind.Array
                ? tail.EnumerateArray().Sum(message =>
                    message.ValueKind == JsonValueKind.Object
                    && message.TryGetProperty("parts", out var parts)
                    && parts.ValueKind == JsonValueKind.Array
                        ? parts.GetArrayLength()
                        : 0)
                : 0;
            var tailRaw = tail.GetRawText();
            var turns = _turnsBySession.TryGetValue(sessionId, out var configuredTurns)
                        && configuredTurns.ValueKind == JsonValueKind.Object
                        && configuredTurns.TryGetProperty("turns", out var nestedTurns)
                        && nestedTurns.ValueKind == JsonValueKind.Array
                ? nestedTurns.Clone()
                : SerializeToElement(Array.Empty<object>());
            var turnRaw = turns.GetRawText();
            return SerializeToElement(new
            {
                status = "complete",
                sessionID = sessionId,
                sourceGeneration = "generation-1",
                windowRevision = "window-1",
                tailStartID = (string?)null,
                archiveDescriptors = descriptors,
                tail,
                turns,
                counts = new
                {
                    descriptors = descriptors.ValueKind == JsonValueKind.Array ? descriptors.GetArrayLength() : 0,
                    messages = tail.ValueKind == JsonValueKind.Array ? tail.GetArrayLength() : 0,
                    parts = partCount,
                    textUnits = tailRaw.Length,
                    decodedBytes = Encoding.UTF8.GetByteCount(tailRaw),
                    turns = turns.GetArrayLength(),
                    turnIdentities = CountTurnIdentities(turns),
                    turnTextUnits = turnRaw.Length,
                    turnDecodedBytes = Encoding.UTF8.GetByteCount(turnRaw),
                },
            });
        }

        private static int CountTurnIdentities(JsonElement turns)
        {
            var count = 0;
            foreach (var turn in turns.EnumerateArray())
            {
                if (turn.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                count += turn.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String ? 1 : 0;
                count += turn.TryGetProperty("startMessageID", out var start) && start.ValueKind == JsonValueKind.String ? 1 : 0;
                count += ArrayLength(turn, "messageIDs");
                count += ArrayLength(turn, "intermediateMessageIDs");
                count += ArrayLength(turn, "compactionBoundaryMessageIDs");
                count += turn.TryGetProperty("finalOutputMessageID", out var finalOutput)
                         && finalOutput.ValueKind == JsonValueKind.String
                    ? 1
                    : 0;
                if (turn.TryGetProperty("compaction", out var compaction) && compaction.ValueKind == JsonValueKind.Object)
                {
                    count += 2;
                    count += ArrayLength(compaction, "preCompactionMessageIDs");
                    count += ArrayLength(compaction, "postCompactionMessageIDs");
                    count += ArrayLength(compaction, "syntheticPromptMessageIDs");
                    count += ArrayLength(compaction, "replayPromptMessageIDs");
                    count += compaction.TryGetProperty("recallMarkerID", out var recallMarker)
                             && recallMarker.ValueKind == JsonValueKind.String
                        ? 1
                        : 0;
                    count += compaction.TryGetProperty("recallTailStartMessageID", out var recallTailStart)
                             && recallTailStart.ValueKind == JsonValueKind.String
                        ? 1
                        : 0;
                }
            }

            return count;
        }

        private static int ArrayLength(JsonElement element, string propertyName)
        {
            return element.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.Array
                ? value.GetArrayLength()
                : 0;
        }

        public void SetStatus(string sessionId, object status)
        {
            lock (_sync)
            {
                _statusBySession[sessionId] = SerializeToElement(status);
            }
        }

        public void PushCurrentStatusEvent(string sessionId)
        {
            JsonElement status;
            lock (_sync)
            {
                status = _statusBySession.TryGetValue(sessionId, out var configured)
                    ? configured.Clone()
                    : SerializeToElement(new { type = "idle" });
            }

            PushEvent("session.status", new
            {
                sessionID = sessionId,
                status,
            });
        }

        public void SetSessionTitle(string title)
        {
            lock (_sync)
            {
                _sessionTitle = title;
            }
        }

        public void SetRevertMessageId(string? messageId)
        {
            lock (_sync)
            {
                _revertMessageId = messageId;
            }
        }

        public void SetShareUri(Uri? shareUri)
        {
            lock (_sync)
            {
                _shareUri = shareUri;
            }
        }

        public void SetPermissions(string sessionId, IReadOnlyList<object> permissions)
        {
            lock (_sync)
            {
                _permissionsBySession[sessionId] = SerializeToElement(permissions);
            }
        }

        public void SetQuestions(string sessionId, IReadOnlyList<object> questions)
        {
            lock (_sync)
            {
                _questionsBySession[sessionId] = SerializeToElement(questions);
            }
        }

        public void SetTodos(string sessionId, IReadOnlyList<object> todos)
        {
            lock (_sync)
            {
                _todosBySession[sessionId] = SerializeToElement(todos);
            }
        }

        public void SetTodoPayload(string sessionId, object payload)
        {
            lock (_sync)
            {
                _todosBySession[sessionId] = SerializeToElement(payload);
            }
        }

        public void DisableTodoRoute()
        {
            lock (_sync)
            {
                _todoRouteSupported = false;
            }
        }

        public void SetTurnsPayload(string sessionId, object payload)
        {
            lock (_sync)
            {
                _rawTurnsBySession.Remove(sessionId);
                _turnsBySession[sessionId] = SerializeToElement(payload);
            }
        }

        public void SetTurnsRawJson(string sessionId, string json)
        {
            lock (_sync)
            {
                _turnsBySession.Remove(sessionId);
                _rawTurnsBySession[sessionId] = json;
            }
        }

        public void DisableTurnsRoute()
        {
            lock (_sync)
            {
                _turnsRouteSupported = false;
            }
        }

        public void FailTurnsRouteWithServerError()
        {
            Interlocked.Exchange(ref _failTurnsRouteWithServerError, 1);
        }

        public void DisableStagedContextRoute()
        {
            lock (_sync)
            {
                _stagedContextRouteSupported = false;
            }
        }

        public void DisableVisibleContextHistoryRoute()
        {
            lock (_sync)
            {
                _visibleContextHistoryRouteSupported = false;
            }
        }

        public void DisableCompactionRecallRoute()
        {
            lock (_sync)
            {
                _compactionRecallRouteSupported = false;
            }
        }

        public void SetProviderPayload(object payload)
        {
            lock (_sync)
            {
                _providerRawJson = null;
                _providerPayload = SerializeToElement(payload);
            }
        }

        public void SetAgentsPayload(object payload)
        {
            lock (_sync)
            {
                _agentsRawJson = null;
                _agentsPayload = SerializeToElement(payload);
            }
        }

        public void SetCommandsPayload(object payload)
        {
            lock (_sync)
            {
                _commandsRawJson = null;
                _commandsPayload = SerializeToElement(payload);
            }
        }

        public void SetProviderRawJson(string json)
        {
            lock (_sync)
            {
                _providerRawJson = json;
            }
        }

        public void SetAgentsRawJson(string json)
        {
            lock (_sync)
            {
                _agentsRawJson = json;
            }
        }

        public void SetCommandsRawJson(string json)
        {
            lock (_sync)
            {
                _commandsRawJson = json;
            }
        }

        public void DisableProviderRoute()
        {
            lock (_sync)
            {
                _providerRouteSupported = false;
            }
        }

        public void DisableAgentRoute()
        {
            lock (_sync)
            {
                _agentRouteSupported = false;
            }
        }

        public void FailNextProviderRoute()
        {
            Interlocked.Exchange(ref _failNextProviderRoute, 1);
        }

        public void FailNextAgentRoute()
        {
            Interlocked.Exchange(ref _failNextAgentRoute, 1);
        }

        public void FailNextCommandRoute()
        {
            Interlocked.Exchange(ref _failNextCommandRoute, 1);
        }

        public void DisableCommandListRoute()
        {
            lock (_sync)
            {
                _commandListRouteSupported = false;
            }
        }

        public void DisableSessionCatalogRoute()
        {
            lock (_sync)
            {
                _sessionCatalogRouteSupported = false;
            }
        }

        public void DisableChildrenRoute()
        {
            lock (_sync)
            {
                _childrenRouteSupported = false;
            }
        }

        public void SetSessionCatalogPayload(object payload)
        {
            lock (_sync)
            {
                _sessionCatalogPayload = SerializeToElement(payload);
            }
        }

        public void SetExactTaskChildSessions(
            params (string SourceMessageId, string ToolCallId, string ChildSessionId, string ParentSessionId)[] origins)
        {
            SetChildrenPayload(origins.Select(origin => new
            {
                id = origin.ChildSessionId,
                parentSessionId = origin.ParentSessionId,
                title = "Task child",
                metadata = new
                {
                    taskOrigin = new
                    {
                        parentSessionId = origin.ParentSessionId,
                        sourceMessageId = origin.SourceMessageId,
                        toolCallId = origin.ToolCallId,
                        childSessionId = origin.ChildSessionId,
                        agent = "general",
                        background = false,
                    },
                },
            }).ToArray());
        }

        public void SetChildrenPayload(object payload)
        {
            lock (_sync)
            {
                _childrenPayload = SerializeToElement(payload);
            }
        }

        public void SetCompactedRangePayload(object payload)
        {
            lock (_sync)
            {
                _compactedRangePayload = SerializeToElement(payload);
            }
        }

        public void SetCompactedRangePayload(string markerId, object payload)
        {
            lock (_sync)
            {
                _compactedRangePayloadsByMarker[markerId] = SerializeToElement(payload);
            }
        }

        public void PushEvent(string type, object properties)
        {
            ApplyEventToTranscriptProjection(type, properties);
            var payload = SerializeToElement(properties);
            if (string.Equals(type, "session.idle", StringComparison.Ordinal)
                && (GetOptionalString(payload, "sessionID") ?? GetOptionalString(payload, "sessionId")) is { } idleSessionId)
            {
                PushCurrentStatusEvent(idleSessionId);
                PushEventWithoutTranscriptProjection(type, properties);
                return;
            }

            if (string.Equals(type, "session.updated", StringComparison.Ordinal)
                && !payload.TryGetProperty("info", out _)
                && string.Equals(
                    GetOptionalString(payload, "sessionID") ?? GetOptionalString(payload, "sessionId"),
                    SessionId,
                    StringComparison.Ordinal))
            {
                if (TryCreateCompleteMessageUpdate(properties, out var latestMessageProperties, out _))
                {
                    PushEventWithoutTranscriptProjection("message.updated", latestMessageProperties);
                }

                PushEventWithoutTranscriptProjection(type, new
                {
                    sessionID = SessionId,
                    info = GetSessionInfo(),
                });
                return;
            }

            if (string.Equals(type, "message.part.updated", StringComparison.Ordinal)
                && TryCreateCompletePartUpdate(properties, out var messageProperties, out var partProperties, out var partSessionId))
            {
                PushEventWithoutTranscriptProjection("message.updated", messageProperties);
                PushEventWithoutTranscriptProjection(type, partProperties);
                if (string.Equals(partSessionId, SessionId, StringComparison.Ordinal))
                {
                    PushEventWithoutTranscriptProjection("session.updated", new
                    {
                        sessionID = partSessionId,
                        info = GetSessionInfo(),
                    });
                    PushCurrentStatusEvent(partSessionId);
                }

                return;
            }

            if (string.Equals(type, "message.updated", StringComparison.Ordinal)
                && TryCreateCompleteMessageUpdate(properties, out var completeProperties, out var sessionId))
            {
                PushEventWithoutTranscriptProjection(type, completeProperties);
                if (string.Equals(sessionId, SessionId, StringComparison.Ordinal))
                {
                    PushEventWithoutTranscriptProjection("session.updated", new
                    {
                        sessionID = sessionId,
                        info = GetSessionInfo(),
                    });
                    PushCurrentStatusEvent(sessionId);
                }

                return;
            }

            PushEventWithoutTranscriptProjection(type, properties);
        }

        private bool TryCreateCompletePartUpdate(
            object properties,
            out object messageProperties,
            out object partProperties,
            out string sessionId)
        {
            var payload = SerializeToElement(properties);
            sessionId = GetOptionalString(payload, "sessionID")
                        ?? GetOptionalString(payload, "sessionId")
                        ?? string.Empty;
            if (!payload.TryGetProperty("part", out var suppliedPart)
                || suppliedPart.ValueKind != JsonValueKind.Object
                || GetOptionalString(suppliedPart, "type") is not null
                || GetOptionalString(suppliedPart, "id") is not { } suppliedPartId
                || string.IsNullOrWhiteSpace(sessionId))
            {
                messageProperties = properties;
                partProperties = properties;
                return false;
            }

            lock (_sync)
            {
                if (!_messagesBySession.TryGetValue(sessionId, out var messages)
                    || messages.ValueKind != JsonValueKind.Array)
                {
                    messageProperties = properties;
                    partProperties = properties;
                    return false;
                }

                foreach (var message in messages.EnumerateArray())
                {
                    if (message.ValueKind != JsonValueKind.Object
                        || !message.TryGetProperty("info", out var info)
                        || info.ValueKind != JsonValueKind.Object
                        || !message.TryGetProperty("parts", out var parts)
                        || parts.ValueKind != JsonValueKind.Array)
                    {
                        continue;
                    }

                    var part = parts.EnumerateArray().FirstOrDefault(candidate =>
                        candidate.ValueKind == JsonValueKind.Object
                        && string.Equals(GetOptionalString(candidate, "id"), suppliedPartId, StringComparison.Ordinal));
                    if (part.ValueKind != JsonValueKind.Object)
                    {
                        continue;
                    }

                    messageProperties = new Dictionary<string, object?>
                    {
                        ["sessionID"] = sessionId,
                        ["info"] = info.Clone(),
                    };
                    partProperties = new Dictionary<string, object?>
                    {
                        ["sessionID"] = sessionId,
                        ["part"] = part.Clone(),
                    };
                    return true;
                }
            }

            messageProperties = properties;
            partProperties = properties;
            return false;
        }

        private bool TryCreateCompleteMessageUpdate(object properties, out object completeProperties, out string sessionId)
        {
            var payload = SerializeToElement(properties);
            sessionId = GetOptionalString(payload, "sessionID")
                        ?? GetOptionalString(payload, "sessionId")
                        ?? string.Empty;
            var hasInfo = payload.TryGetProperty("info", out var suppliedInfo)
                          && suppliedInfo.ValueKind == JsonValueKind.Object;
            if (string.IsNullOrWhiteSpace(sessionId)
                || hasInfo && GetOptionalString(suppliedInfo, "role") is not null)
            {
                completeProperties = properties;
                return false;
            }

            var suppliedMessageId = hasInfo ? GetOptionalString(suppliedInfo, "id") : null;

            lock (_sync)
            {
                if (!_messagesBySession.TryGetValue(sessionId, out var messages)
                    || messages.ValueKind != JsonValueKind.Array)
                {
                    completeProperties = properties;
                    return false;
                }

                var message = string.IsNullOrWhiteSpace(suppliedMessageId)
                    ? messages.EnumerateArray().LastOrDefault()
                    : messages.EnumerateArray().FirstOrDefault(candidate =>
                        candidate.ValueKind == JsonValueKind.Object
                        && candidate.TryGetProperty("info", out var candidateInfo)
                        && string.Equals(GetOptionalString(candidateInfo, "id"), suppliedMessageId, StringComparison.Ordinal));
                if (message.ValueKind != JsonValueKind.Object
                    || !message.TryGetProperty("info", out var info)
                    || info.ValueKind != JsonValueKind.Object)
                {
                    completeProperties = properties;
                    return false;
                }

                completeProperties = new Dictionary<string, object?>
                {
                    ["sessionID"] = sessionId,
                    ["info"] = info.Clone(),
                };
                return true;
            }
        }

        public void PushEventWithoutTranscriptProjection(string type, object properties)
        {
            BroadcastEvent(new
            {
                type,
                properties,
            });
        }

        private void ApplyEventToTranscriptProjection(string type, object properties)
        {
            var payload = SerializeToElement(properties);
            var info = payload.TryGetProperty("info", out var infoValue) && infoValue.ValueKind == JsonValueKind.Object
                ? infoValue
                : default;
            var part = payload.TryGetProperty("part", out var partValue) && partValue.ValueKind == JsonValueKind.Object
                ? partValue
                : default;
            var sessionId = GetOptionalString(payload, "sessionID")
                            ?? GetOptionalString(payload, "sessionId")
                            ?? (info.ValueKind == JsonValueKind.Object ? GetOptionalString(info, "sessionID") : null)
                            ?? (part.ValueKind == JsonValueKind.Object ? GetOptionalString(part, "sessionID") : null);
            if (string.IsNullOrWhiteSpace(sessionId))
            {
                return;
            }

            lock (_sync)
            {
                if (!_messagesBySession.TryGetValue(sessionId, out var current)
                    || JsonNode.Parse(current.GetRawText()) is not JsonArray messages)
                {
                    return;
                }

                switch (type)
                {
                    case "message.updated" when info.ValueKind == JsonValueKind.Object:
                    {
                        var messageId = GetOptionalString(info, "id");
                        var message = messages.OfType<JsonObject>().FirstOrDefault(candidate =>
                            string.Equals(candidate["info"]?["id"]?.GetValue<string>(), messageId, StringComparison.Ordinal));
                        if (message?["info"] is JsonObject existingInfo
                            && JsonNode.Parse(info.GetRawText()) is JsonObject updatedInfo)
                        {
                            foreach (var property in updatedInfo)
                            {
                                existingInfo[property.Key] = property.Value?.DeepClone();
                            }
                        }
                        else if (GetOptionalString(info, "role") is not null)
                        {
                            messages.Add(new JsonObject
                            {
                                ["info"] = JsonNode.Parse(info.GetRawText()),
                                ["parts"] = new JsonArray(),
                            });
                        }

                        break;
                    }
                    case "message.part.delta":
                    {
                        var messageId = GetOptionalString(payload, "messageID") ?? GetOptionalString(payload, "messageId");
                        var partId = GetOptionalString(payload, "partID") ?? GetOptionalString(payload, "partId");
                        var field = GetOptionalString(payload, "field");
                        var delta = GetOptionalString(payload, "delta");
                        var message = messages.OfType<JsonObject>().FirstOrDefault(candidate =>
                            string.Equals(candidate["info"]?["id"]?.GetValue<string>(), messageId, StringComparison.Ordinal));
                        var target = message?["parts"] is JsonArray parts
                            ? parts.OfType<JsonObject>().FirstOrDefault(candidate =>
                                string.Equals(candidate["id"]?.GetValue<string>(), partId, StringComparison.Ordinal))
                            : null;
                        if (target is not null && field is not null && delta is not null)
                        {
                            target[field] = (target[field]?.GetValue<string>() ?? string.Empty) + delta;
                        }

                        break;
                    }
                    case "message.removed":
                    {
                        var messageId = GetOptionalString(payload, "messageID") ?? GetOptionalString(payload, "id");
                        var index = messages.Select((node, ordinal) => (node, ordinal)).FirstOrDefault(item =>
                            string.Equals(item.node?["info"]?["id"]?.GetValue<string>(), messageId, StringComparison.Ordinal)).ordinal;
                        if (index >= 0 && index < messages.Count
                            && string.Equals(messages[index]?["info"]?["id"]?.GetValue<string>(), messageId, StringComparison.Ordinal))
                        {
                            messages.RemoveAt(index);
                        }

                        break;
                    }
                    case "message.part.updated" when part.ValueKind == JsonValueKind.Object:
                    {
                        var messageId = GetOptionalString(part, "messageID");
                        var partId = GetOptionalString(part, "id");
                        var message = messages.OfType<JsonObject>().FirstOrDefault(candidate =>
                            string.Equals(candidate["info"]?["id"]?.GetValue<string>(), messageId, StringComparison.Ordinal));
                        if (message?["parts"] is JsonArray parts)
                        {
                            var index = parts.Select((node, ordinal) => (node, ordinal)).FirstOrDefault(item =>
                                string.Equals(item.node?["id"]?.GetValue<string>(), partId, StringComparison.Ordinal)).ordinal;
                            var replacement = JsonNode.Parse(part.GetRawText());
                            if (index >= 0 && index < parts.Count
                                && string.Equals(parts[index]?["id"]?.GetValue<string>(), partId, StringComparison.Ordinal))
                            {
                                parts[index] = replacement;
                            }
                            else
                            {
                                parts.Add(replacement);
                            }
                        }

                        break;
                    }
                    case "message.part.removed":
                    {
                        var messageId = GetOptionalString(payload, "messageID");
                        var partId = GetOptionalString(payload, "partID") ?? GetOptionalString(payload, "id");
                        var message = messages.OfType<JsonObject>().FirstOrDefault(candidate =>
                            string.Equals(candidate["info"]?["id"]?.GetValue<string>(), messageId, StringComparison.Ordinal));
                        if (message?["parts"] is JsonArray parts)
                        {
                            var match = parts.FirstOrDefault(node => string.Equals(node?["id"]?.GetValue<string>(), partId, StringComparison.Ordinal));
                            if (match is not null)
                            {
                                parts.Remove(match);
                            }
                        }

                        break;
                    }
                }

                _messagesBySession[sessionId] = SerializeToElement(messages);
            }
        }

        private static string? GetOptionalString(JsonElement element, string propertyName)
        {
            return element.ValueKind == JsonValueKind.Object
                   && element.TryGetProperty(propertyName, out var value)
                   && value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : null;
        }

        public void CloseEventStreams()
        {
            SseStream[] streams;
            lock (_sync)
            {
                streams = _eventStreams.ToArray();
                _eventStreams.Clear();
            }

            foreach (var stream in streams)
            {
                stream.Complete();
            }
        }

        public async Task WaitForEventConnectionsAsync(int expected, TimeSpan timeout)
        {
            await WaitUntilAsync(() => Volatile.Read(ref _eventConnectionCount) >= expected, timeout);
        }

        public void Dispose()
        {
            CloseEventStreams();
        }

        private void BroadcastEvent(object payload)
        {
            var json = JsonSerializer.Serialize(payload);
            var sessionId = GetPayloadSessionId(json);
            SseStream[] streams;
            lock (_sync)
            {
                streams = _eventStreams.ToArray();
            }

            foreach (var stream in streams)
            {
                if (sessionId is not null
                    && stream.SessionIdFilter is not null
                    && !string.Equals(stream.SessionIdFilter, sessionId, StringComparison.Ordinal))
                {
                    continue;
                }

                stream.WriteEvent(json);
            }
        }

        private static string? GetPayloadSessionId(string json)
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.TryGetProperty("properties", out var properties)
                   && properties.ValueKind == JsonValueKind.Object
                   && properties.TryGetProperty("sessionID", out var sessionId)
                   && sessionId.ValueKind == JsonValueKind.String
                ? sessionId.GetString()
                : null;
        }

        private static string? GetQueryValue(Uri? uri, string name)
        {
            var query = uri?.Query;
            if (string.IsNullOrWhiteSpace(query) || query.Length <= 1)
            {
                return null;
            }

            foreach (var pair in query[1..].Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var equalsIndex = pair.IndexOf('=', StringComparison.Ordinal);
                var key = equalsIndex < 0 ? pair : pair[..equalsIndex];
                if (!string.Equals(Uri.UnescapeDataString(key), name, StringComparison.Ordinal))
                {
                    continue;
                }

                var value = equalsIndex < 0 ? string.Empty : pair[(equalsIndex + 1)..];
                return Uri.UnescapeDataString(value.Replace("+", " ", StringComparison.Ordinal));
            }

            return null;
        }

        private JsonElement GetMessages(string sessionId)
        {
            lock (_sync)
            {
                return _messagesBySession.TryGetValue(sessionId, out var messages)
                    ? messages.Clone()
                    : SerializeToElement(Array.Empty<object>());
            }
        }

        private JsonElement GetStatusMap()
        {
            lock (_sync)
            {
                var writer = new ArrayBufferWriter<byte>();
                using var jsonWriter = new Utf8JsonWriter(writer);
                jsonWriter.WriteStartObject();
                foreach (var pair in _statusBySession)
                {
                    jsonWriter.WritePropertyName(pair.Key);
                    pair.Value.WriteTo(jsonWriter);
                }

                jsonWriter.WriteEndObject();
                jsonWriter.Flush();
                using var document = JsonDocument.Parse(writer.WrittenMemory);
                return document.RootElement.Clone();
            }
        }

        private JsonElement GetSessionInfo(string? sessionId = null)
        {
            lock (_sync)
            {
                var writer = new ArrayBufferWriter<byte>();
                using var jsonWriter = new Utf8JsonWriter(writer);
                jsonWriter.WriteStartObject();
                jsonWriter.WriteString("id", sessionId ?? SessionId);
                jsonWriter.WriteString("title", _sessionTitle);
                if (!string.IsNullOrWhiteSpace(_revertMessageId))
                {
                    jsonWriter.WritePropertyName("revert");
                    jsonWriter.WriteStartObject();
                    jsonWriter.WriteString("messageID", _revertMessageId);
                    jsonWriter.WriteEndObject();
                }

                if (_shareUri is not null)
                {
                    jsonWriter.WritePropertyName("share");
                    jsonWriter.WriteStartObject();
                    jsonWriter.WriteString("url", _shareUri.ToString());
                    jsonWriter.WriteEndObject();
                }

                jsonWriter.WriteEndObject();
                jsonWriter.Flush();
                using var document = JsonDocument.Parse(writer.WrittenMemory);
                return document.RootElement.Clone();
            }
        }

        private JsonElement GetPermissions(string sessionId)
        {
            lock (_sync)
            {
                return _permissionsBySession.TryGetValue(sessionId, out var permissions)
                    ? permissions.Clone()
                    : SerializeToElement(Array.Empty<object>());
            }
        }

        private JsonElement GetAllPermissions()
        {
            lock (_sync)
            {
                return SerializeToElement(_permissionsBySession.Values
                    .SelectMany(static permissions => permissions.EnumerateArray().Select(item => item.Clone()))
                    .ToArray());
            }
        }

        private JsonElement GetQuestions(string sessionId)
        {
            lock (_sync)
            {
                return _questionsBySession.TryGetValue(sessionId, out var questions)
                    ? questions.Clone()
                    : SerializeToElement(Array.Empty<object>());
            }
        }

        private JsonElement GetAllQuestions()
        {
            lock (_sync)
            {
                return SerializeToElement(_questionsBySession.Values
                    .SelectMany(static questions => questions.EnumerateArray().Select(item => item.Clone()))
                    .ToArray());
            }
        }

        private void ClearPermissionRequest(string? requestId)
        {
            ClearOperatorRequest(_permissionsBySession, requestId);
        }

        private void ClearQuestionRequest(string? requestId)
        {
            ClearOperatorRequest(_questionsBySession, requestId);
        }

        private void ClearOperatorRequest(Dictionary<string, JsonElement> requestsBySession, string? requestId)
        {
            lock (_sync)
            {
                foreach (var pair in requestsBySession.ToArray())
                {
                    var remaining = pair.Value.EnumerateArray()
                        .Where(item => !string.Equals(TryGetJsonString(item, "id"), requestId, StringComparison.Ordinal))
                        .Select(static item => item.Clone())
                        .ToArray();
                    requestsBySession[pair.Key] = SerializeToElement(remaining);
                }
            }
        }

        private static string? GetRouteRequestId(string path)
        {
            var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
            return segments.Length >= 2 ? segments[1] : null;
        }

        private static string? TryGetJsonString(JsonElement element, string propertyName)
        {
            return element.ValueKind == JsonValueKind.Object
                && element.TryGetProperty(propertyName, out var value)
                && value.ValueKind == JsonValueKind.String
                    ? value.GetString()
                    : null;
        }

        private JsonElement GetTodos(string sessionId)
        {
            lock (_sync)
            {
                return _todosBySession.TryGetValue(sessionId, out var todos)
                    ? todos.Clone()
                    : SerializeToElement(Array.Empty<object>());
            }
        }

        private async Task<HttpResponseMessage> HandleAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri?.AbsolutePath ?? string.Empty;
            lock (_sync)
            {
                _requestPaths.Add(path);
                _requestCountsByPath[path] = _requestCountsByPath.TryGetValue(path, out var count) ? count + 1 : 1;
            }

            if (request.Method == HttpMethod.Post
                && path.StartsWith("/session/", StringComparison.Ordinal)
                && path.EndsWith("/prompt_async", StringComparison.Ordinal))
            {
                return await HandlePromptAsync(request, cancellationToken).ConfigureAwait(false);
            }

            if (request.Method == HttpMethod.Get && path == $"/session/{SessionId}/transcript_window")
            {
                DelayedResponseGate? gate;
                lock (_sync)
                {
                    gate = _nextMessageRefreshGate;
                    _nextMessageRefreshGate = null;
                }

                if (gate is not null)
                {
                    var response = JsonResponse(GetTranscriptWindow(SessionId));
                    gate.MarkStarted();
                    await gate.WaitForReleaseAsync(cancellationToken).ConfigureAwait(false);
                    return response;
                }
            }

            if (request.Method == HttpMethod.Get && path == $"/session/{SessionId}")
            {
                DelayedResponseGate? gate;
                lock (_sync)
                {
                    gate = _nextSessionInfoGate;
                    _nextSessionInfoGate = null;
                }

                if (gate is not null)
                {
                    var response = JsonResponse(GetSessionInfo());
                    gate.MarkStarted();
                    await gate.WaitForReleaseAsync(cancellationToken).ConfigureAwait(false);
                    return response;
                }
            }

            if (request.Method == HttpMethod.Get && path == $"/session/{SessionId}/todo")
            {
                DelayedResponseGate? gate;
                lock (_sync)
                {
                    gate = _nextTodoGate;
                    _nextTodoGate = null;
                }

                if (gate is not null)
                {
                    gate.MarkStarted();
                    await gate.WaitForReleaseAsync(cancellationToken).ConfigureAwait(false);
                }
            }

            if ((request.Method == HttpMethod.Post || request.Method == HttpMethod.Delete)
                && (path.StartsWith($"/session/{SessionId}/context/stage", StringComparison.Ordinal)
                    || request.Method == HttpMethod.Post
                    && (path.StartsWith("/permission/", StringComparison.Ordinal)
                        || path.StartsWith("/question/", StringComparison.Ordinal))))
            {
                var response = Handle(request);
                DelayedResponseGate? gate;
                lock (_sync)
                {
                    if (path.StartsWith($"/session/{SessionId}/context/stage", StringComparison.Ordinal))
                    {
                        gate = _nextStagedContextGate;
                        _nextStagedContextGate = null;
                    }
                    else if (path.StartsWith("/permission/", StringComparison.Ordinal))
                    {
                        gate = _nextPermissionReplyGate;
                        _nextPermissionReplyGate = null;
                    }
                    else
                    {
                        gate = _nextQuestionReplyGate;
                        _nextQuestionReplyGate = null;
                    }
                }

                if (gate is not null)
                {
                    gate.MarkStarted();
                    await gate.WaitForReleaseAsync(cancellationToken).ConfigureAwait(false);
                }

                return response;
            }

            return Handle(request);
        }

        private async Task<HttpResponseMessage> HandlePromptAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastPromptBodyJson = request.Content?.ReadAsStringAsync(cancellationToken).GetAwaiter().GetResult();
            lock (_sync)
            {
                if (LastPromptBodyJson is not null)
                {
                    _promptBodyJsons.Add(LastPromptBodyJson);
                }
            }

            LastPromptDiagnosticHeader = request.Headers.TryGetValues(OpenCodeRuntimeStreamDiagnostics.CorrelationHeaderName, out var diagnosticHeaders)
                ? diagnosticHeaders.FirstOrDefault()
                : null;

            DelayedResponseGate? gate;
            lock (_sync)
            {
                gate = _nextPromptGate;
                _nextPromptGate = null;
            }

            if (gate is not null)
            {
                gate.MarkStarted();
                await gate.WaitForReleaseAsync(cancellationToken).ConfigureAwait(false);
            }

            if (Interlocked.Exchange(ref _failNextPrompt, 0) == 1)
            {
                return new HttpResponseMessage(HttpStatusCode.InternalServerError)
                {
                    Content = new StringContent("prompt failed"),
                };
            }

            var path = request.RequestUri?.AbsolutePath ?? string.Empty;
            var encodedSessionId = path["/session/".Length..^"/prompt_async".Length].Trim('/');
            SetStatus(Uri.UnescapeDataString(encodedSessionId), new { type = "busy" });
            SetRevertMessageId(null);
            BroadcastEvent(new { type = "session.updated", properties = new { sessionID = SessionId, info = GetSessionInfo() } });
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        }

        private HttpResponseMessage Handle(HttpRequestMessage request)
        {
            var path = request.RequestUri?.AbsolutePath ?? string.Empty;
            if (request.Method == HttpMethod.Get && path == "/global/health")
            {
                return JsonResponse(new { ok = true });
            }

            if (request.Method == HttpMethod.Get && path == "/debug/stream-diagnostics")
            {
                return JsonResponse(new
                {
                    schema = "opencode.avalonia.stream.diagnostics.v1",
                    enabled = true,
                    limit = 512,
                    dropped = 0,
                    overflow = false,
                    events = new object[]
                    {
                        new
                        {
                            seq = 1,
                            relativeMs = 1,
                            stage = "prompt.route",
                            action = "returned",
                            routeMode = "prompt-async",
                            correlation = LastPromptDiagnosticHeader,
                            match = true,
                        },
                    },
                });
            }

            if (request.Method == HttpMethod.Get && path == "/debug/compaction-incident")
            {
                var actionToken = LastRuntimeActionDiagnosticHeader ?? "ocac-000000000000000000000000";
                return JsonResponse(new
                {
                    schema = OpenCodeCompactionIncidentRecorder.Schema,
                    actionToken,
                    available = true,
                    persistenceFailed = false,
                    firstSequence = 1,
                    lastSequence = 4,
                    persistedThroughSequence = 4,
                    records = new object[]
                    {
                        new
                        {
                            schema = OpenCodeCompactionIncidentRecorder.Schema,
                            actionToken,
                            sequence = 1,
                            elapsedMs = 1,
                            layer = "summarize.route",
                            action = "returned",
                            facts = new { auto = false },
                        },
                        new
                        {
                            schema = OpenCodeCompactionIncidentRecorder.Schema,
                            actionToken,
                            sequence = 2,
                            elapsedMs = 2,
                            layer = "compaction.process",
                            action = "completed",
                            facts = new { auto = false },
                        },
                        new
                        {
                            schema = OpenCodeCompactionIncidentRecorder.Schema,
                            actionToken,
                            sequence = 3,
                            elapsedMs = 3,
                            layer = "event.v2",
                            action = "published",
                            eventType = "session.compacted",
                            eventToken = "event:0123456789abcdef",
                        },
                        new
                        {
                            schema = OpenCodeCompactionIncidentRecorder.Schema,
                            actionToken,
                            sequence = 4,
                            elapsedMs = 4,
                            layer = "route.global",
                            action = "write",
                            eventType = "session.compacted",
                            eventToken = "event:0123456789abcdef",
                        },
                    },
                });
            }

            if (request.Method == HttpMethod.Get && path == "/provider")
            {
                if (Interlocked.Exchange(ref _failNextProviderRoute, 0) == 1)
                {
                    return new HttpResponseMessage(HttpStatusCode.InternalServerError)
                    {
                        Content = new StringContent("provider transient failure"),
                    };
                }

                lock (_sync)
                {
                    if (!_providerRouteSupported)
                    {
                        return new HttpResponseMessage(HttpStatusCode.NotFound)
                        {
                            Content = new StringContent(path),
                        };
                    }

                    if (_providerRawJson is not null)
                    {
                        return new HttpResponseMessage(HttpStatusCode.OK)
                        {
                            Content = new StringContent(_providerRawJson, Encoding.UTF8, "application/json"),
                        };
                    }

                    return JsonResponse(_providerPayload.Clone());
                }
            }

            if (request.Method == HttpMethod.Get && path == "/agent")
            {
                if (Interlocked.Exchange(ref _failNextAgentRoute, 0) == 1)
                {
                    return new HttpResponseMessage(HttpStatusCode.InternalServerError)
                    {
                        Content = new StringContent("agent transient failure"),
                    };
                }

                lock (_sync)
                {
                    if (!_agentRouteSupported)
                    {
                        return new HttpResponseMessage(HttpStatusCode.NotFound)
                        {
                            Content = new StringContent(path),
                        };
                    }

                    if (_agentsRawJson is not null)
                    {
                        return new HttpResponseMessage(HttpStatusCode.OK)
                        {
                            Content = new StringContent(_agentsRawJson, Encoding.UTF8, "application/json"),
                        };
                    }

                    return JsonResponse(_agentsPayload.Clone());
                }
            }

            if (request.Method == HttpMethod.Get && path == "/command")
            {
                if (Interlocked.Exchange(ref _failNextCommandRoute, 0) == 1)
                {
                    return new HttpResponseMessage(HttpStatusCode.InternalServerError)
                    {
                        Content = new StringContent("command transient failure"),
                    };
                }

                lock (_sync)
                {
                    if (!_commandListRouteSupported)
                    {
                        return new HttpResponseMessage(HttpStatusCode.NotFound)
                        {
                            Content = new StringContent(path),
                        };
                    }

                    if (_commandsRawJson is not null)
                    {
                        return new HttpResponseMessage(HttpStatusCode.OK)
                        {
                            Content = new StringContent(_commandsRawJson, Encoding.UTF8, "application/json"),
                        };
                    }

                    return JsonResponse(_commandsPayload.Clone());
                }
            }

            if (request.Method == HttpMethod.Post && path == "/session")
            {
                Interlocked.Increment(ref _createSessionRequestCount);
                LastCreateSessionBodyJson = request.Content?.ReadAsStringAsync().GetAwaiter().GetResult();
                lock (_sync)
                {
                    if (!string.IsNullOrWhiteSpace(_nextSessionId))
                    {
                        _sessionId = _nextSessionId!;
                        _nextSessionId = null;
                        _messagesBySession.TryAdd(_sessionId, SerializeToElement(Array.Empty<object>()));
                        _statusBySession.TryAdd(_sessionId, SerializeToElement(new { type = "idle" }));
                        _permissionsBySession.TryAdd(_sessionId, SerializeToElement(Array.Empty<object>()));
                        _questionsBySession.TryAdd(_sessionId, SerializeToElement(Array.Empty<object>()));
                        _todosBySession.TryAdd(_sessionId, SerializeToElement(Array.Empty<object>()));
                        _turnsBySession.TryAdd(_sessionId, SerializeToElement(new { turns = Array.Empty<object>() }));
                    }

                    if (!string.IsNullOrWhiteSpace(LastCreateSessionBodyJson))
                    {
                        using var createBody = JsonDocument.Parse(LastCreateSessionBodyJson);
                        if (createBody.RootElement.TryGetProperty("title", out var title) && title.ValueKind == JsonValueKind.String)
                        {
                            _sessionTitle = title.GetString() ?? string.Empty;
                        }
                    }
                }

                return JsonResponse(GetSessionInfo());
            }

            if (request.Method == HttpMethod.Get && path == "/session")
            {
                lock (_sync)
                {
                    if (!_sessionCatalogRouteSupported)
                    {
                        return new HttpResponseMessage(HttpStatusCode.NotFound)
                        {
                            Content = new StringContent(path),
                        };
                    }

                    return JsonResponse(_sessionCatalogPayload.Clone());
                }
            }

            if (request.Method == HttpMethod.Get && path.StartsWith("/session/", StringComparison.Ordinal)
                && path != "/session/status"
                && !path.Contains("/message", StringComparison.Ordinal)
                && !path.Contains("/todo", StringComparison.Ordinal)
                && !path.Contains("/turns", StringComparison.Ordinal)
                && !path.Contains("/children", StringComparison.Ordinal)
                && !path.Contains("/compacted_range", StringComparison.Ordinal)
                && !path.Contains("/transcript_window", StringComparison.Ordinal)
                && !path.Contains("/prompt_async", StringComparison.Ordinal)
                && !path.Contains("/context/", StringComparison.Ordinal)
                && !path.Contains("/command", StringComparison.Ordinal)
                && !path.Contains("/shell", StringComparison.Ordinal)
                && !path.Contains("/abort", StringComparison.Ordinal)
                && !path.Contains("/summarize", StringComparison.Ordinal)
                && !path.Contains("/revert", StringComparison.Ordinal)
                && !path.Contains("/unrevert", StringComparison.Ordinal)
                && !path.Contains("/fork", StringComparison.Ordinal)
                && !path.Contains("/share", StringComparison.Ordinal))
            {
                var requestedSessionId = Uri.UnescapeDataString(path["/session/".Length..]);
                if (string.Equals(requestedSessionId, SessionId, StringComparison.Ordinal))
                {
                    return JsonResponse(GetSessionInfo());
                }

                lock (_sync)
                {
                    if (_messagesBySession.ContainsKey(requestedSessionId))
                    {
                        return JsonResponse(GetSessionInfo(requestedSessionId));
                    }

                    if (!_sessionCatalogRouteSupported)
                    {
                        return new HttpResponseMessage(HttpStatusCode.NotFound)
                        {
                            Content = new StringContent(path),
                        };
                    }

                    foreach (var item in EnumerateCatalogItems(_sessionCatalogPayload))
                    {
                        if (TryGetCatalogItemId(item, out var itemId)
                            && string.Equals(itemId, requestedSessionId, StringComparison.Ordinal))
                        {
                            return JsonResponse(item.Clone());
                        }
                    }
                }

                return new HttpResponseMessage(HttpStatusCode.NotFound)
                {
                    Content = new StringContent(path),
                };
            }

            if (request.Method == HttpMethod.Get && path == "/event")
            {
                var sessionFilter = GetQueryValue(request.RequestUri, "sessionID");
                lock (_sync)
                {
                    _eventRequestPaths.Add(request.RequestUri?.PathAndQuery ?? path);
                    if (sessionFilter is not null && _rejectFilteredEventStreams)
                    {
                        return new HttpResponseMessage(HttpStatusCode.NotFound)
                        {
                            Content = new StringContent(path),
                        };
                    }
                }

                var stream = new SseStream(sessionFilter);
                lock (_sync)
                {
                    _eventStreams.Add(stream);
                }

                Interlocked.Increment(ref _eventConnectionCount);
                stream.WriteEvent(JsonSerializer.Serialize(new
                {
                    type = "server.connected",
                    properties = new { },
                }));

                var response = new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StreamContent(stream),
                };
                response.Content.Headers.ContentType = MediaTypeHeaderValue.Parse("text/event-stream");
                return response;
            }

            if (request.Method == HttpMethod.Get && path == "/session/status")
            {
                return JsonResponse(GetStatusMap());
            }

            if (request.Method == HttpMethod.Get
                && path.StartsWith("/session/", StringComparison.Ordinal)
                && path.EndsWith("/transcript_window", StringComparison.Ordinal))
            {
                var encodedSessionId = path["/session/".Length..^"/transcript_window".Length].Trim('/');
                return JsonResponse(GetTranscriptWindow(Uri.UnescapeDataString(encodedSessionId)));
            }

            if (request.Method == HttpMethod.Get && path == $"/session/{SessionId}/message")
            {
                return JsonResponse(GetMessages(SessionId));
            }

            if (request.Method == HttpMethod.Get
                && path.StartsWith("/session/", StringComparison.Ordinal)
                && path.EndsWith("/message", StringComparison.Ordinal))
            {
                var encodedSessionId = path["/session/".Length..^"/message".Length].Trim('/');
                return JsonResponse(GetMessages(Uri.UnescapeDataString(encodedSessionId)));
            }

            if (request.Method == HttpMethod.Get && path == $"/session/{SessionId}/todo")
            {
                lock (_sync)
                {
                    if (!_todoRouteSupported)
                    {
                        return new HttpResponseMessage(HttpStatusCode.NotFound)
                        {
                            Content = new StringContent(path),
                        };
                    }
                }

                return JsonResponse(GetTodos(SessionId));
            }

            if (request.Method == HttpMethod.Get && path == $"/session/{SessionId}/turns")
            {
                if (Volatile.Read(ref _failTurnsRouteWithServerError) == 1)
                {
                    return new HttpResponseMessage(HttpStatusCode.InternalServerError)
                    {
                        Content = new StringContent("turns transient failure"),
                    };
                }

                lock (_sync)
                {
                    if (!_turnsRouteSupported)
                    {
                        return new HttpResponseMessage(HttpStatusCode.NotFound)
                        {
                            Content = new StringContent(path),
                        };
                    }

                    if (_rawTurnsBySession.TryGetValue(SessionId, out var rawJson))
                    {
                        return new HttpResponseMessage(HttpStatusCode.OK)
                        {
                            Content = new StringContent(rawJson, Encoding.UTF8, "application/json"),
                        };
                    }

                    return JsonResponse(_turnsBySession.TryGetValue(SessionId, out var turns)
                        ? turns.Clone()
                        : SerializeToElement(new { turns = Array.Empty<object>() }));
                }
            }

            if (request.Method == HttpMethod.Get && path == $"/session/{SessionId}/children")
            {
                lock (_sync)
                {
                    if (!_childrenRouteSupported)
                    {
                        return new HttpResponseMessage(HttpStatusCode.NotFound)
                        {
                            Content = new StringContent(path),
                        };
                    }

                    return JsonResponse(_childrenPayload.Clone());
                }
            }

            if (request.Method == HttpMethod.Get && path == $"/session/{SessionId}/compacted_range")
            {
                lock (_sync)
                {
                    LastCompactedRangePathAndQuery = request.RequestUri?.PathAndQuery ?? path;
                    if (!_compactionRecallRouteSupported)
                    {
                        return new HttpResponseMessage(HttpStatusCode.NotFound)
                        {
                            Content = new StringContent(path),
                        };
                    }

                    var markerId = GetQueryValue(request.RequestUri, "marker");
                    if (!string.IsNullOrWhiteSpace(markerId) && _compactedRangePayloadsByMarker.TryGetValue(markerId, out var markerPayload))
                    {
                        return JsonResponse(markerPayload.Clone());
                    }

                    return JsonResponse(_compactedRangePayload.Clone());
                }
            }

            if (request.Method == HttpMethod.Get && path == "/permission")
            {
                return JsonResponse(GetAllPermissions());
            }

            if (request.Method == HttpMethod.Get && path == "/question")
            {
                return JsonResponse(GetAllQuestions());
            }

            if (request.Method == HttpMethod.Post && path == $"/session/{SessionId}/context/stage")
            {
                lock (_sync)
                {
                    if (!_stagedContextRouteSupported)
                    {
                        return new HttpResponseMessage(HttpStatusCode.NotFound)
                        {
                            Content = new StringContent(path),
                        };
                    }
                }

                LastStagedContextBodyJson = request.Content?.ReadAsStringAsync().GetAwaiter().GetResult();
                var contextId = "ctx-test";
                JsonElement parts = default;
                if (!string.IsNullOrWhiteSpace(LastStagedContextBodyJson))
                {
                    using var body = JsonDocument.Parse(LastStagedContextBodyJson);
                    if (body.RootElement.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String)
                    {
                        contextId = id.GetString() ?? contextId;
                    }

                    parts = body.RootElement.GetProperty("parts").Clone();
                }

                var item = SerializeToElement(new { id = contextId, sessionID = SessionId, mode = "next_prompt", visibility = "provider_only", consume = "once", parts, time = new { created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() } });
                lock (_sync)
                {
                    _stagedContexts[contextId] = item;
                }

                return Interlocked.Exchange(ref _returnMismatchedStagedContextResponse, 0) == 1
                    ? JsonResponse(new { id = contextId, sessionID = SessionId, mode = "manual", visibility = "provider_only", consume = "once", parts, time = new { created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() } })
                    : JsonResponse(item);
            }

            if (request.Method == HttpMethod.Get && path == $"/session/{SessionId}/context/stage")
            {
                lock (_sync)
                {
                    if (!_stagedContextRouteSupported)
                    {
                        return new HttpResponseMessage(HttpStatusCode.NotFound)
                        {
                            Content = new StringContent(path),
                        };
                    }

                    return JsonResponse(_stagedContexts.Values.Select(static item => item.Clone()).ToArray());
                }
            }

            if (request.Method == HttpMethod.Post && path == $"/session/{SessionId}/message")
            {
                lock (_sync)
                {
                    if (!_visibleContextHistoryRouteSupported)
                    {
                        return new HttpResponseMessage(HttpStatusCode.NotFound)
                        {
                            Content = new StringContent(path),
                        };
                    }
                }

                LastVisibleContextBodyJson = request.Content?.ReadAsStringAsync().GetAwaiter().GetResult();
                if (Interlocked.Exchange(ref _failNextVisibleContextAppend, 0) == 1)
                {
                    return new HttpResponseMessage(HttpStatusCode.InternalServerError)
                    {
                        Content = new StringContent("visible context append failed"),
                    };
                }

                if (Interlocked.Exchange(ref _returnMalformedVisibleContextAppendResponse, 0) == 1)
                {
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent("{", Encoding.UTF8, "application/json"),
                    };
                }

                var text = string.Empty;
                var visibleMessageId = "msg_visible_context";
                Dictionary<string, string>? metadata = null;
                if (!string.IsNullOrWhiteSpace(LastVisibleContextBodyJson))
                {
                    using var body = JsonDocument.Parse(LastVisibleContextBodyJson);
                    if (!body.RootElement.TryGetProperty("noReply", out var noReply) || noReply.ValueKind != JsonValueKind.True)
                    {
                        return new HttpResponseMessage(HttpStatusCode.BadRequest)
                        {
                            Content = new StringContent("visible context append must use noReply"),
                        };
                    }

                    if (body.RootElement.TryGetProperty("messageID", out var messageId) && messageId.ValueKind == JsonValueKind.String)
                    {
                        visibleMessageId = messageId.GetString() ?? visibleMessageId;
                    }

                    var part = body.RootElement.GetProperty("parts")[0];
                    text = part.GetProperty("text").GetString() ?? string.Empty;
                    if (part.TryGetProperty("metadata", out var metadataElement) && metadataElement.ValueKind == JsonValueKind.Object)
                    {
                        metadata = metadataElement.EnumerateObject()
                            .Where(property => property.Value.ValueKind == JsonValueKind.String)
                            .ToDictionary(property => property.Name, property => property.Value.GetString() ?? string.Empty, StringComparer.Ordinal);
                    }
                }

                var response = SerializeToElement(new
                {
                    info = new
                    {
                        id = visibleMessageId,
                        role = "user",
                        time = new
                        {
                            created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                        },
                    },
                    parts = new object[]
                    {
                        new
                        {
                            id = "prt_visible_context",
                            type = "text",
                            text,
                            metadata,
                        },
                    },
                });
                lock (_sync)
                {
                    var messages = _messagesBySession.TryGetValue(SessionId, out var current)
                        && JsonNode.Parse(current.GetRawText()) is JsonArray existing
                            ? existing
                            : new JsonArray();
                    messages.Add(JsonNode.Parse(response.GetRawText()));
                    _messagesBySession[SessionId] = SerializeToElement(messages);
                }

                return JsonResponse(response);
            }

            if (request.Method == HttpMethod.Delete
                && (path == $"/session/{SessionId}/context/stage"
                    || path.StartsWith($"/session/{SessionId}/context/stage/", StringComparison.Ordinal)))
            {
                lock (_sync)
                {
                    if (!_stagedContextRouteSupported)
                    {
                        return new HttpResponseMessage(HttpStatusCode.NotFound)
                        {
                            Content = new StringContent(path),
                        };
                    }
                }

                LastStagedContextClearPath = path;
                lock (_sync)
                {
                    var prefix = $"/session/{SessionId}/context/stage/";
                    if (path.StartsWith(prefix, StringComparison.Ordinal))
                    {
                        _stagedContexts.Remove(Uri.UnescapeDataString(path[prefix.Length..]));
                    }
                    else
                    {
                        _stagedContexts.Clear();
                    }
                }
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            }

            if (request.Method == HttpMethod.Post && path == $"/session/{SessionId}/command")
            {
                LastCommandBodyJson = request.Content?.ReadAsStringAsync().GetAwaiter().GetResult();
                SetStatus(SessionId, new { type = "busy" });
                return JsonResponse(new { ok = true });
            }

            if (request.Method == HttpMethod.Post && path == $"/session/{SessionId}/shell")
            {
                LastShellBodyJson = request.Content?.ReadAsStringAsync().GetAwaiter().GetResult();
                SetStatus(SessionId, new { type = "busy" });
                return JsonResponse(new { ok = true });
            }

            if (request.Method == HttpMethod.Post && path == $"/session/{SessionId}/abort")
            {
                Interlocked.Increment(ref _abortRequestCount);
                SetStatus(SessionId, new { type = "idle" });
                return JsonResponse(new { ok = true });
            }

            if (request.Method == HttpMethod.Post && path == $"/session/{SessionId}/summarize")
            {
                LastRuntimeActionDiagnosticHeader = request.Headers.TryGetValues(OpenCodeRuntimeStreamDiagnostics.CorrelationHeaderName, out var diagnosticHeaders)
                    ? diagnosticHeaders.FirstOrDefault()
                    : null;
                if (Interlocked.Exchange(ref _failNextRuntimeAction, 0) == 1)
                {
                    return new HttpResponseMessage(HttpStatusCode.InternalServerError)
                    {
                        Content = new StringContent("runtime action failed"),
                    };
                }

                LastRuntimeActionPath = path;
                LastRuntimeActionMethod = request.Method.Method;
                LastRuntimeActionBodyJson = request.Content?.ReadAsStringAsync().GetAwaiter().GetResult();
                BroadcastEvent(new { type = "session.compacted", properties = new { sessionID = SessionId } });
                return JsonResponse(new { status = "ok" });
            }

            if (request.Method == HttpMethod.Post && path == $"/session/{SessionId}/revert")
            {
                if (Interlocked.Exchange(ref _failNextRuntimeAction, 0) == 1)
                {
                    return new HttpResponseMessage(HttpStatusCode.InternalServerError)
                    {
                        Content = new StringContent("runtime action failed"),
                    };
                }

                LastRuntimeActionPath = path;
                LastRuntimeActionMethod = request.Method.Method;
                LastRuntimeActionBodyJson = request.Content?.ReadAsStringAsync().GetAwaiter().GetResult();
                if (!string.IsNullOrWhiteSpace(LastRuntimeActionBodyJson))
                {
                    using var body = JsonDocument.Parse(LastRuntimeActionBodyJson);
                    if (body.RootElement.TryGetProperty("messageID", out var messageId) && messageId.ValueKind == JsonValueKind.String)
                    {
                        SetRevertMessageId(messageId.GetString());
                    }
                }

                BroadcastEvent(new { type = "session.updated", properties = new { sessionID = SessionId, info = GetSessionInfo() } });
                return JsonResponse(new { status = "ok" });
            }

            if (request.Method == HttpMethod.Post && path == $"/session/{SessionId}/unrevert")
            {
                if (Interlocked.Exchange(ref _failNextRuntimeAction, 0) == 1)
                {
                    return new HttpResponseMessage(HttpStatusCode.InternalServerError)
                    {
                        Content = new StringContent("runtime action failed"),
                    };
                }

                LastRuntimeActionPath = path;
                LastRuntimeActionMethod = request.Method.Method;
                LastRuntimeActionBodyJson = request.Content?.ReadAsStringAsync().GetAwaiter().GetResult();
                SetRevertMessageId(null);
                BroadcastEvent(new { type = "session.updated", properties = new { sessionID = SessionId, info = GetSessionInfo() } });
                return JsonResponse(new { status = "ok" });
            }

            if (request.Method == HttpMethod.Post && path == $"/session/{SessionId}/fork")
            {
                if (Interlocked.Exchange(ref _failNextRuntimeAction, 0) == 1)
                {
                    return new HttpResponseMessage(HttpStatusCode.InternalServerError)
                    {
                        Content = new StringContent("runtime action failed"),
                    };
                }

                LastRuntimeActionPath = path;
                LastRuntimeActionMethod = request.Method.Method;
                LastRuntimeActionBodyJson = request.Content?.ReadAsStringAsync().GetAwaiter().GetResult();
                return JsonResponse(new { session = new { id = "ses-fork", parentID = SessionId, title = "Forked session" }, status = "forked" });
            }

            if (request.Method == HttpMethod.Post && path == $"/session/{SessionId}/share")
            {
                if (Interlocked.Exchange(ref _failNextRuntimeAction, 0) == 1)
                {
                    return new HttpResponseMessage(HttpStatusCode.InternalServerError)
                    {
                        Content = new StringContent("runtime action failed"),
                    };
                }

                LastRuntimeActionPath = path;
                LastRuntimeActionMethod = request.Method.Method;
                LastRuntimeActionBodyJson = request.Content?.ReadAsStringAsync().GetAwaiter().GetResult();
                SetShareUri(new Uri("https://example.com/share/ses"));
                BroadcastEvent(new { type = "session.updated", properties = new { sessionID = SessionId, info = GetSessionInfo() } });
                return JsonResponse(new { status = "shared", url = "https://example.com/share/ses" });
            }

            if (request.Method == HttpMethod.Delete && path == $"/session/{SessionId}/share")
            {
                if (Interlocked.Exchange(ref _failNextRuntimeAction, 0) == 1)
                {
                    return new HttpResponseMessage(HttpStatusCode.InternalServerError)
                    {
                        Content = new StringContent("runtime action failed"),
                    };
                }

                LastRuntimeActionPath = path;
                LastRuntimeActionMethod = request.Method.Method;
                LastRuntimeActionBodyJson = request.Content?.ReadAsStringAsync().GetAwaiter().GetResult();
                SetShareUri(null);
                BroadcastEvent(new { type = "session.updated", properties = new { sessionID = SessionId, info = GetSessionInfo() } });
                return JsonResponse(new { status = "unshared" });
            }

            if (request.Method == HttpMethod.Post && path.StartsWith("/permission/", StringComparison.Ordinal))
            {
                var replyBodyJson = request.Content?.ReadAsStringAsync().GetAwaiter().GetResult();
                lock (_sync)
                {
                    LastPermissionReplyBodyJson = replyBodyJson;
                    if (replyBodyJson is not null)
                    {
                        _permissionReplyBodyJsons.Add(replyBodyJson);
                    }
                }

                if (Interlocked.Exchange(ref _failNextPermissionReply, 0) == 1)
                {
                    return new HttpResponseMessage(HttpStatusCode.InternalServerError)
                    {
                        Content = new StringContent("permission reply failed"),
                    };
                }

                Interlocked.Increment(ref _permissionReplyCount);
                ClearPermissionRequest(GetRouteRequestId(path));
                return JsonResponse(new { ok = true });
            }

            if (request.Method == HttpMethod.Post && path.StartsWith("/question/", StringComparison.Ordinal))
            {
                Interlocked.Increment(ref _questionReplyCount);
                ClearQuestionRequest(GetRouteRequestId(path));
                return JsonResponse(new { ok = true });
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound)
            {
                Content = new StringContent(path),
            };
        }

        private static IEnumerable<JsonElement> EnumerateCatalogItems(JsonElement payload)
        {
            var items = payload.ValueKind == JsonValueKind.Object && payload.TryGetProperty("sessions", out var sessions)
                ? sessions
                : payload;
            return items.ValueKind == JsonValueKind.Array
                ? items.EnumerateArray().Select(item => item.Clone()).ToArray()
                : Array.Empty<JsonElement>();
        }

        private static bool TryGetCatalogItemId(JsonElement item, out string? sessionId)
        {
            sessionId = null;
            if (item.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            foreach (var propertyName in new[] { "id", "sessionID", "sessionId" })
            {
                if (item.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.String)
                {
                    sessionId = value.GetString();
                    return !string.IsNullOrWhiteSpace(sessionId);
                }
            }

            return false;
        }

        private static HttpResponseMessage JsonResponse(object payload)
        {
            var json = payload is JsonElement element
                ? element.GetRawText()
                : JsonSerializer.Serialize(payload);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json"),
            };
        }

        private static JsonElement SerializeToElement(object value)
        {
            using var document = JsonDocument.Parse(JsonSerializer.Serialize(value));
            return document.RootElement.Clone();
        }

        private sealed class FakeOpenCodeHttpHandler(FakeOpenCodeServer server) : HttpMessageHandler
        {
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                var response = await server.HandleAsync(request, cancellationToken).ConfigureAwait(false);
                response.RequestMessage ??= request;
                return response;
            }
        }

        public sealed class DelayedResponseGate
        {
            private readonly TaskCompletionSource<object?> _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
            private readonly TaskCompletionSource<object?> _released = new(TaskCreationOptions.RunContinuationsAsynchronously);

            public Task Started => _started.Task;

            public void Release()
            {
                _released.TrySetResult(null);
            }

            internal void MarkStarted()
            {
                _started.TrySetResult(null);
            }

            internal Task WaitForReleaseAsync(CancellationToken cancellationToken)
            {
                return _released.Task.WaitAsync(cancellationToken);
            }
        }
    }

    private sealed class SseStream(string? sessionIdFilter) : Stream
    {
        private readonly Channel<byte[]> _chunks = Channel.CreateUnbounded<byte[]>();
        private byte[]? _currentChunk;
        private int _currentOffset;

        public string? SessionIdFilter { get; } = sessionIdFilter;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public void WriteEvent(string json)
        {
            _chunks.Writer.TryWrite(Encoding.UTF8.GetBytes($"data: {json}\n\n"));
        }

        public void Complete()
        {
            _chunks.Writer.TryComplete();
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            return ReadAsync(buffer.AsMemory(offset, count)).AsTask().GetAwaiter().GetResult();
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (TryCopyCurrentChunk(buffer.Span, out var copied))
            {
                return copied;
            }

            while (await _chunks.Reader.WaitToReadAsync(cancellationToken).ConfigureAwait(false))
            {
                if (!_chunks.Reader.TryRead(out var chunk))
                {
                    continue;
                }

                _currentChunk = chunk;
                _currentOffset = 0;
                if (TryCopyCurrentChunk(buffer.Span, out copied))
                {
                    return copied;
                }
            }

            return 0;
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotSupportedException();
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Complete();
            }

            base.Dispose(disposing);
        }

        private bool TryCopyCurrentChunk(Span<byte> buffer, out int copied)
        {
            copied = 0;
            if (_currentChunk is null)
            {
                return false;
            }

            var remaining = _currentChunk.Length - _currentOffset;
            if (remaining <= 0)
            {
                _currentChunk = null;
                _currentOffset = 0;
                return false;
            }

            copied = Math.Min(buffer.Length, remaining);
            _currentChunk.AsSpan(_currentOffset, copied).CopyTo(buffer);
            _currentOffset += copied;
            if (_currentOffset >= _currentChunk.Length)
            {
                _currentChunk = null;
                _currentOffset = 0;
            }

            return true;
        }
    }
}

internal static class RuntimeApiGuardAssertions
{
    public static void AssertEditorBrowsable(MemberInfo member, EditorBrowsableState expected)
    {
        var attribute = member.GetCustomAttribute<EditorBrowsableAttribute>();

        Assert.NotNull(attribute);
        Assert.Equal(expected, attribute!.State);
    }
}
