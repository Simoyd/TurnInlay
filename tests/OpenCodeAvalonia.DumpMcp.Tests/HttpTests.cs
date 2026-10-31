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
            Inbox = Directory.CreateDirectory(Path.Combine(Root, "inbox")).FullName,
            Limits = limits ?? new()
        };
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
            Assert.Equal(7, listing.GetProperty("tools").GetArrayLength());
            var status = await Rpc("tools/call", new { name = "server_status", arguments = new { } });
            Assert.Equal("idle", status.GetProperty("structuredContent").GetProperty("admission").GetString());
            Assert.Equal(typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion,
                status.GetProperty("structuredContent").GetProperty("serverVersion").GetString());
            var dumps = await Rpc("tools/call", new { name = "list_dumps", arguments = new { } });
            Assert.Empty(dumps.GetProperty("structuredContent").GetProperty("entries").EnumerateArray());
            var invalid = await Rpc("tools/call", new { name = "start_inspection", arguments = new { dumpId = new string('0', 32), operation = "Object", arguments = new { address = "1", command = "exit" } } });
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
