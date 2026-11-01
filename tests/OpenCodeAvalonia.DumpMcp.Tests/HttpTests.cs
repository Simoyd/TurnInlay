using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Reflection;
using System.Text.Json;
using OpenCodeAvalonia.DumpMcp;
using Xunit;

namespace OpenCodeAvalonia.DumpMcp.Tests;

public sealed class TestWorkspace : IDisposable
{
    public string Root { get; } = Path.Combine(AppContext.BaseDirectory, "fixtures", Guid.NewGuid().ToString("N"));
    public ServerConfiguration Configuration { get; }
    public TestWorkspace(Limits? limits = null)
    {
        Directory.CreateDirectory(Root);
        Configuration = new()
        {
            BindAddress = "127.0.0.1", AllowedPeer = "127.0.0.1", Port = FreePort(),
            StateRoot = Directory.CreateDirectory(Path.Combine(Root, "state")).FullName,
            Limits = limits ?? new()
        };
    }
    public string Dump(string name = "fixture.dmp")
    {
        var path = Path.Combine(Root, name);
        File.WriteAllBytes(path, new byte[256]);
        return path;
    }
    private static int FreePort()
    {
        using var socket = new TcpListener(IPAddress.Loopback, 0);
        socket.Start();
        return ((IPEndPoint)socket.LocalEndpoint).Port;
    }
    public void Dispose() => Directory.Delete(Root, true);
}

public sealed class HttpTests
{
    [Fact]
    public async Task Initialize_list_and_call_use_authenticated_real_http_transport()
    {
        using var workspace = new TestWorkspace();
        string retained;
        using (var store = new ResultStore(workspace.Configuration))
        {
            var result = store.Create("unavailable-backend-evidence");
            retained = result.Receipt.JobId;
            result.Append("stderr", [0xff]);
            result.Receipt.State = "failed_process_or_start";
            result.Save();
        }
        var token = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
        await using var app = Program.CreateApplication(workspace.Configuration, token);
        await app.StartAsync();
        using var client = new HttpClient { BaseAddress = new Uri($"http://{workspace.Configuration.Host}"), Timeout = TimeSpan.FromSeconds(10) };
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        client.DefaultRequestHeaders.Accept.ParseAdd("text/event-stream");
        try
        {
            var initialize = await Rpc("initialize", new { protocolVersion = "2025-11-25", capabilities = new { }, clientInfo = new { name = "deterministic-tests", version = "1" } });
            Assert.Equal("2025-11-25", initialize.GetProperty("protocolVersion").GetString());
            var listing = await Rpc("tools/list", new { });
            Assert.Equal(8, listing.GetProperty("tools").GetArrayLength());
            var expectedShapes = new Dictionary<string, string[]>
            {
                ["server_status"] = [], ["list_sessions"] = ["cursor"],
                ["open_dump"] = ["name", "path"], ["send_command"] = ["sessionId", "text"],
                ["read_output"] = ["cursor", "jobId"],
                ["close_dump"] = ["sessionId"], ["forget_result"] = ["jobId"],
                ["refresh_session"] = ["sessionId"]
            };
            foreach (var tool in listing.GetProperty("tools").EnumerateArray())
            {
                var schema = tool.GetProperty("inputSchema");
                var names = schema.TryGetProperty("properties", out var properties)
                    ? properties.EnumerateObject().Select(p => p.Name).Order().ToArray() : [];
                Assert.Equal(expectedShapes[tool.GetProperty("name").GetString()!], names);
            }
            var status = await Rpc("tools/call", new { name = "server_status", arguments = new { } });
            Assert.Equal("available", status.GetProperty("structuredContent").GetProperty("admission").GetString());
            Assert.Equal("unavailable", status.GetProperty("structuredContent").GetProperty("analyzer").GetProperty("readiness").GetString());
            var analyzer = status.GetProperty("structuredContent").GetProperty("analyzer");
            Assert.True(analyzer.TryGetProperty("defaultSosPath", out _));
            Assert.False(analyzer.TryGetProperty("sosPackage", out _)); // No fabricated package pin.
            var evidence = await Rpc("tools/call", new { name = "read_output", arguments = new { jobId = retained } });
            Assert.Equal("ff", evidence.GetProperty("structuredContent").GetProperty("output")[0].GetProperty("text").GetString());
            Assert.Equal(typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion,
                status.GetProperty("structuredContent").GetProperty("serverVersion").GetString());
            var dumps = await Rpc("tools/call", new { name = "list_sessions", arguments = new { } });
            Assert.Empty(dumps.GetProperty("structuredContent").GetProperty("entries").EnumerateArray());
            var invalid = await Rpc("tools/call", new { name = "send_command", arguments = new { sessionId = new string('0', 32), text = "r", unexpected = true } });
            Assert.True(invalid.GetProperty("isError").GetBoolean());
            Assert.Equal("unexpected_argument", invalid.GetProperty("structuredContent").GetProperty("error").GetString());
            var unknown = await Rpc("tools/call", new { name = "server_status", arguments = new { unexpected = true } });
            Assert.True(unknown.GetProperty("isError").GetBoolean());
            client.DefaultRequestHeaders.Authorization = null;
            using var unauthorized = await client.PostAsJsonAsync("/mcp", new { jsonrpc = "2.0", id = 2, method = "tools/list" });
            Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        }
        finally { await app.StopAsync(); }

        async Task<JsonElement> Rpc(string method, object parameters)
        {
            using var response = await client.PostAsJsonAsync("/mcp", new { jsonrpc = "2.0", id = 1, method, @params = parameters });
            response.EnsureSuccessStatusCode();
            var body = await response.Content.ReadAsStringAsync();
            var json = body.StartsWith("event:", StringComparison.Ordinal) || body.StartsWith("data:", StringComparison.Ordinal)
                ? body.Split('\n').Single(line => line.StartsWith("data: ", StringComparison.Ordinal))[6..] : body;
            using var document = JsonDocument.Parse(json);
            return document.RootElement.GetProperty("result").Clone();
        }
    }
}
