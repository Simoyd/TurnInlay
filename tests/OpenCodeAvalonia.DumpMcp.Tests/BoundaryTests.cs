using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using OpenCodeAvalonia.DumpMcp;
using Xunit;

namespace OpenCodeAvalonia.DumpMcp.Tests;

public sealed class BoundaryTests
{
    [Theory]
    [InlineData("valid", 200)] [InlineData("missing-auth", 401)] [InlineData("wrong-auth", 401)]
    [InlineData("multi-auth", 401)] [InlineData("host", 403)] [InlineData("origin", 403)]
    [InlineData("peer", 403)] [InlineData("forwarded-peer", 403)] [InlineData("missing-peer", 403)]
    public async Task Auth_host_origin_and_actual_socket_peer_are_required(string mode, int expected)
    {
        using var workspace = new TestWorkspace();
        var token = new string('a', 64);
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Loopback;
        context.Request.Host = new(workspace.Configuration.Host);
        context.Request.Headers.Authorization = "Bearer " + token;
        switch (mode)
        {
            case "missing-auth": context.Request.Headers.Remove("Authorization"); break;
            case "wrong-auth": context.Request.Headers.Authorization = "Bearer " + new string('b', 64); break;
            case "multi-auth": context.Request.Headers.Authorization = new[] { "Bearer " + token, "Bearer " + token }; break;
            case "host": context.Request.Host = new("unapproved.invalid"); break;
            case "origin": context.Request.Headers.Origin = ""; break;
            case "peer": context.Connection.RemoteIpAddress = IPAddress.Parse("192.0.2.1"); break;
            case "forwarded-peer": context.Connection.RemoteIpAddress = IPAddress.Parse("192.0.2.1"); context.Request.Headers["X-Forwarded-For"] = "127.0.0.1"; break;
            case "missing-peer": context.Connection.RemoteIpAddress = null; break;
        }
        bool reached = false;
        await RequestBoundary.Create(workspace.Configuration, token)(context, _ => { reached = true; return Task.CompletedTask; });
        Assert.Equal(expected, context.Response.StatusCode);
        Assert.Equal(expected == 200, reached);
    }

    [Theory]
    [InlineData("../dump.dmp")] [InlineData("C:\\dump.dmp")] [InlineData("dump.dmp:stream")]
    [InlineData("/dump.dmp")] [InlineData("dump.dmp.")] [InlineData("dump.dmp ")]
    public void Input_child_names_reject_paths_aliases_and_streams(string name)
    {
        using var workspace = new TestWorkspace();
        Assert.Throws<BoundaryException>(() => SafePaths.Child(workspace.Root, name));
    }
}
