using System.Reflection;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using OpenCodeAvalonia.LspBroker;
using Xunit;

namespace OpenCodeAvalonia.LspBroker.Tests;

public sealed class LspBrokerCoreTests : IDisposable
{
    private readonly string _root;

    public LspBrokerCoreTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "oca-lsp-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        Directory.CreateDirectory(Path.Combine(_root, "src"));
        File.WriteAllText(Path.Combine(_root, "OpenCodeAvalonia.sln"), "Microsoft Visual Studio Solution File, Format Version 12.00", Encoding.UTF8);
        File.WriteAllText(Path.Combine(_root, "src", "Sample.cs"), "namespace Sample; public sealed class Widget { }", Encoding.UTF8);
    }

    [Fact]
    public void PathGuardRejectsSolutionAndTargetOutsideRoot()
    {
        var outside = Path.Combine(Path.GetTempPath(), "outside-" + Guid.NewGuid().ToString("N") + ".cs");
        File.WriteAllText(outside, "class Outside { }");

        var root = PathGuard.CanonicalizeRoot(_root);

        Assert.Throws<ToolFailureException>(() => PathGuard.CanonicalizeSolution(root, Path.Combine(Path.GetTempPath(), "outside.sln")));
        Assert.Throws<ToolFailureException>(() => PathGuard.CanonicalizeTargetFile(root, outside));
    }

    [Fact]
    public void CommandLineParserRecognizesBrokerCommandsAndOneBasedPositions()
    {
        var hover = CommandLineParser.Parse(["hover", "--root", _root, "src/Sample.cs", "7", "9"]);
        var status = CommandLineParser.Parse(["status", "--root", _root, "--solution", "OpenCodeAvalonia.sln"]);

        Assert.Equal(BrokerCommandKind.Hover, hover.Kind);
        Assert.Equal(7, hover.Line);
        Assert.Equal(9, hover.Character);
        Assert.Equal(BrokerCommandKind.Status, status.Kind);
        Assert.Equal("OpenCodeAvalonia.sln", status.Solution);
        Assert.Throws<CommandLineException>(() => CommandLineParser.Parse(["definition", "--root", _root, "src/Sample.cs", "0", "1"]));
    }

    [Fact]
    public void WorkerIdentityAndStatePathStayUnderArtifactsOcaLsp()
    {
        var root = PathGuard.CanonicalizeRoot(_root);
        var solution = PathGuard.CanonicalizeSolution(root, "OpenCodeAvalonia.sln");
        var identity = WorkerIdentity.Create(root, solution, "/usr/bin/csharp-ls", "0.24.0.0", "10.0.100");
        var stateDirectory = StatePaths.GetWorkerDirectory(root, identity.WorkerKey);

        Assert.StartsWith(Path.Combine(root, "artifacts", "oca-lsp"), stateDirectory, StringComparison.Ordinal);
        Assert.Contains(root, string.Join('\n', identity.Root, identity.Solution));
        Assert.Contains("csharp-ls", identity.ServerCommand);
        Assert.DoesNotContain("token", identity.WorkerKey, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task WorkerModeRejectsStateDirectoryOutsideExpectedArtifactsWorkerPath()
    {
        var root = PathGuard.CanonicalizeRoot(_root);
        var solution = PathGuard.CanonicalizeSolution(root, "OpenCodeAvalonia.sln");
        var identity = WorkerIdentity.Create(root, solution, "/usr/bin/csharp-ls", "0.24.0.0", "10.0.100");
        var rejectedStateDirectory = Path.Combine(root, "logs", identity.WorkerKey);
        var command = new BrokerCommand(
            BrokerCommandKind.Worker,
            root,
            solution,
            null,
            null,
            null,
            rejectedStateDirectory,
            identity.WorkerKey,
            identity.ServerPath,
            identity.ServerVersion,
            identity.DotnetVersion,
            ShowHelp: false);

        var exception = await Assert.ThrowsAsync<ToolFailureException>(() => BrokerWorker.RunAsync(command, CancellationToken.None));

        Assert.Equal("workerStateDirectoryMismatch", exception.Code);
        Assert.False(Directory.Exists(rejectedStateDirectory));
    }

    [Fact]
    public void TokenIsStoredPrivatelyAndNotEmittedInStatusJson()
    {
        var root = PathGuard.CanonicalizeRoot(_root);
        var solution = PathGuard.CanonicalizeSolution(root, "OpenCodeAvalonia.sln");
        var identity = WorkerIdentity.Create(root, solution, "/usr/bin/csharp-ls", "0.24.0.0", "10.0.100");
        var stateDirectory = StatePaths.GetWorkerDirectory(root, identity.WorkerKey);
        StatePaths.EnsurePrivateDirectory(stateDirectory);
        var token = TokenStore.CreateOrRead(StatePaths.GetTokenPath(stateDirectory));
        var state = new WorkerState(1, identity.WorkerKey, 123, 4567, true, root, solution, stateDirectory, DateTimeOffset.UnixEpoch, identity, new JsonObject { ["positionEncoding"] = "utf-16" });

        var json = WorkerResponses.Status(state).ToJsonString(BrokerJson.Options);

        Assert.Equal(64, token.Length);
        Assert.DoesNotContain(token, json, StringComparison.Ordinal);
        Assert.DoesNotContain("X-Oca-Lsp-Token", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void LoopbackSecurityRequiresTokenAndRejectsUnexpectedHostAndOrigin()
    {
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Host"] = "127.0.0.1:1234",
            [LoopbackSecurity.TokenHeader] = "secret",
        };

        var accepted = LoopbackSecurity.Validate(new IPEndPoint(IPAddress.Loopback, 42), headers, "secret");
        headers["Host"] = "example.test";
        var hostRejected = LoopbackSecurity.Validate(new IPEndPoint(IPAddress.Loopback, 42), headers, "secret");
        headers["Host"] = "127.0.0.1:1234";
        headers["Origin"] = "http://example.test";
        var originRejected = LoopbackSecurity.Validate(new IPEndPoint(IPAddress.Loopback, 42), headers, "secret");
        headers.Remove("Origin");
        headers[LoopbackSecurity.TokenHeader] = "wrong";
        var tokenRejected = LoopbackSecurity.Validate(new IPEndPoint(IPAddress.Loopback, 42), headers, "secret");

        Assert.True(accepted.Accepted);
        Assert.False(hostRejected.Accepted);
        Assert.Equal("hostRejected", hostRejected.Code);
        Assert.False(originRejected.Accepted);
        Assert.Equal("originRejected", originRejected.Code);
        Assert.False(tokenRejected.Accepted);
        Assert.Equal("tokenRejected", tokenRejected.Code);
    }

    [Fact]
    public async Task JsonRpcFramingRoundTripsContentLengthMessages()
    {
        await using var stream = new MemoryStream();
        var message = new JsonObject
        {
            ["jsonrpc"] = "2.0",
            ["id"] = 1,
            ["method"] = "textDocument/hover",
        };

        await JsonRpcFraming.WriteAsync(stream, message, CancellationToken.None);
        stream.Position = 0;
        var parsed = await JsonRpcFraming.ReadAsync(stream, CancellationToken.None);

        Assert.NotNull(parsed);
        Assert.Equal("2.0", parsed!["jsonrpc"]!.GetValue<string>());
        Assert.Equal("textDocument/hover", parsed["method"]!.GetValue<string>());
    }

    [Fact]
    public void InitializePayloadUsesTaskRootWorkspaceAndUtf16Only()
    {
        var root = PathGuard.CanonicalizeRoot(_root);
        var payload = LspProtocol.CreateInitializeParams(root);
        var capabilities = payload["capabilities"]!.AsObject();

        Assert.Equal(Environment.ProcessId, payload["processId"]!.GetValue<int>());
        Assert.Equal("OpenCodeAvalonia.LspBroker", payload["clientInfo"]!["name"]!.GetValue<string>());
        Assert.Equal(PathGuard.FileUri(root + Path.DirectorySeparatorChar), payload["rootUri"]!.GetValue<string>());
        Assert.Equal(PathGuard.FileUri(root + Path.DirectorySeparatorChar), payload["workspaceFolders"]![0]!["uri"]!.GetValue<string>());
        Assert.Equal("utf-16", capabilities["general"]!["positionEncodings"]![0]!.GetValue<string>());
        Assert.False(capabilities["workspace"]!["applyEdit"]!.GetValue<bool>());
        Assert.False(capabilities["window"]!["workDoneProgress"]!.GetValue<bool>());
    }

    [Fact]
    public void ServerRequestPolicyHandlesKnownRequestsAndRejectsUnknownRequests()
    {
        var configuration = ServerRequestPolicy.CreateResponse(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = 1, ["method"] = "workspace/configuration" });
        var applyEdit = ServerRequestPolicy.CreateResponse(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = 2, ["method"] = "workspace/applyEdit" });
        var unknown = ServerRequestPolicy.CreateResponse(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = 3, ["method"] = "workspace/executeCommand" });

        Assert.IsType<JsonArray>(configuration["result"]);
        Assert.False(applyEdit["result"]!["applied"]!.GetValue<bool>());
        Assert.Equal(-32601, unknown["error"]!["code"]!.GetValue<int>());
    }

    [Fact]
    public void DocumentSyncTrackerUsesDidOpenThenMonotonicDidChangeVersions()
    {
        var tracker = new DocumentSyncTracker();
        var file = Path.Combine(_root, "src", "Sample.cs");
        var uri = PathGuard.FileUri(file);

        var opened = tracker.Update(file, uri, "class A { }");
        var unchanged = tracker.Update(file, uri, "class A { }");
        var changed = tracker.Update(file, uri, "class A { string Value; }");

        Assert.NotNull(opened);
        Assert.Equal("textDocument/didOpen", opened!.Method);
        Assert.Equal(1, opened.Parameters["textDocument"]!["version"]!.GetValue<int>());
        Assert.Null(unchanged);
        Assert.NotNull(changed);
        Assert.Equal("textDocument/didChange", changed!.Method);
        Assert.Equal(2, changed.Parameters["textDocument"]!["version"]!.GetValue<int>());
    }

    [Fact]
    public async Task StopSendsExitEvenWhenShutdownWriteFails()
    {
        var root = PathGuard.CanonicalizeRoot(_root);
        var solution = PathGuard.CanonicalizeSolution(root, "OpenCodeAvalonia.sln");
        var identity = WorkerIdentity.Create(root, solution, "/usr/bin/csharp-ls", "0.24.0.0", "10.0.100");
        var logPath = Path.Combine(root, "worker.log");
        await using var log = new WorkerLog(logPath);
        using var lsp = new CSharpLspClient(root, solution, identity, log);
        var stream = new FailFirstWriteStream();
        SetInputStream(lsp, stream);

        await lsp.StopAsync(CancellationToken.None);

        Assert.Contains("\"method\":\"exit\"", stream.WrittenText, StringComparison.Ordinal);
        Assert.Contains("shutdown failed", await File.ReadAllTextAsync(logPath), StringComparison.Ordinal);
    }

    [Fact]
    public async Task StopRetriesExitAfterExitWriteFails()
    {
        var root = PathGuard.CanonicalizeRoot(_root);
        var solution = PathGuard.CanonicalizeSolution(root, "OpenCodeAvalonia.sln");
        var identity = WorkerIdentity.Create(root, solution, "/usr/bin/csharp-ls", "0.24.0.0", "10.0.100");
        var logPath = Path.Combine(root, "worker.log");
        await using var log = new WorkerLog(logPath);
        using var lsp = new CSharpLspClient(root, solution, identity, log);
        var stream = new FailFirstWriteStream(1, 2, 3);
        SetInputStream(lsp, stream);

        var exception = await Assert.ThrowsAsync<ToolFailureException>(() => lsp.StopAsync(CancellationToken.None));
        await lsp.StopAsync(CancellationToken.None);

        Assert.Equal("lspExitFailed", exception.Code);
        Assert.Contains("\"method\":\"exit\"", stream.WrittenText, StringComparison.Ordinal);
        Assert.Contains("exit failed", await File.ReadAllTextAsync(logPath), StringComparison.Ordinal);
    }

    [Fact]
    public void OutputFormatterUsesRootRelativePathsAndTruncationMetadata()
    {
        var file = Path.Combine(_root, "src", "Sample.cs");
        var locations = new JsonArray();
        for (var i = 0; i < 205; i++)
        {
            locations.Add(new JsonObject
            {
                ["uri"] = PathGuard.FileUri(file),
                ["range"] = Range(0, i),
            });
        }

        var result = LspOutputFormatter.Locations("references", _root, file, new LspPosition(0, 0), locations);

        Assert.True(result["ok"]!.GetValue<bool>());
        Assert.True(result["truncated"]!.GetValue<bool>());
        Assert.Equal("src/Sample.cs", result["file"]!.GetValue<string>());
        Assert.Equal(200, result["data"]!["locations"]!.AsArray().Count);
        Assert.Equal("src/Sample.cs", result["data"]!["locations"]![0]!["path"]!.GetValue<string>());
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private static JsonObject Range(int line, int character)
    {
        return new JsonObject
        {
            ["start"] = new JsonObject { ["line"] = line, ["character"] = character },
            ["end"] = new JsonObject { ["line"] = line, ["character"] = character + 1 },
        };
    }

    private static void SetInputStream(CSharpLspClient lsp, Stream stream)
    {
        var field = typeof(CSharpLspClient).GetField("_input", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        field.SetValue(lsp, stream);
    }

    private sealed class FailFirstWriteStream : Stream
    {
        private readonly int[] _failedWrites;
        private readonly MemoryStream _written = new();
        private int _writeCount;

        public FailFirstWriteStream(params int[] failedWrites)
        {
            _failedWrites = failedWrites.Length == 0 ? new[] { 1 } : failedWrites;
        }

        public string WrittenText => Encoding.UTF8.GetString(_written.ToArray());

        public override bool CanRead => false;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => _written.Length;

        public override long Position
        {
            get => _written.Position;
            set => throw new NotSupportedException();
        }

        public override void Flush()
        {
        }

        public override Task FlushAsync(CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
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
            var writeNumber = Interlocked.Increment(ref _writeCount);
            if (Array.IndexOf(_failedWrites, writeNumber) >= 0)
            {
                throw new IOException("injected write failure");
            }

            _written.Write(buffer, offset, count);
        }

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            var writeNumber = Interlocked.Increment(ref _writeCount);
            if (Array.IndexOf(_failedWrites, writeNumber) >= 0)
            {
                throw new IOException("injected write failure");
            }

            return _written.WriteAsync(buffer, cancellationToken);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _written.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
