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
    [InlineData(InspectionOperation.Runtimes, "{}", "runtimes")]
    [InlineData(InspectionOperation.RuntimeVersion, "{}", "eeversion")]
    [InlineData(InspectionOperation.Modules, "{}", "lm")]
    [InlineData(InspectionOperation.Threads, "{}", "clrthreads")]
    [InlineData(InspectionOperation.GcHeap, "{}", "eeheap -gc")]
    [InlineData(InspectionOperation.HeapStatistics, "{}", "dumpheap -stat")]
    [InlineData(InspectionOperation.ManagedStacks, "{\"threadIndex\":4,\"includeLocals\":true}", "~4s|!sos.clrstack -a")]
    [InlineData(InspectionOperation.ManagedStacks, "{\"allThreads\":true}", "clrstack -all")]
    [InlineData(InspectionOperation.ObjectsByType, "{\"typeFilter\":\"System.List`1[Foo]\"}", "dumpheap -type System.List`1[Foo]")]
    [InlineData(InspectionOperation.ObjectsByMethodTable, "{\"methodTable\":\"0XABC\"}", "dumpheap -mt 0xabc")]
    [InlineData(InspectionOperation.Object, "{\"address\":\"AB\",\"noFields\":true}", "dumpobj -nofields 0xab")]
    [InlineData(InspectionOperation.Array, "{\"address\":\"AB\",\"start\":0,\"length\":2,\"details\":true,\"noFields\":true}", "dumparray -start 0 -length 2 -details -nofields 0xab")]
    [InlineData(InspectionOperation.GcRoot, "{\"address\":\"AB\",\"noStacks\":true,\"rootLimit\":2}", "gcroot -nostacks -limit 2 0xab")]
    [InlineData(InspectionOperation.AsyncStateMachines, "{\"address\":\"ab\",\"methodTable\":\"cd\",\"typeFilter\":\"Foo\",\"includeTasks\":true,\"includeCompleted\":true,\"fields\":true,\"statistics\":true}", "dumpasync --address 0xab --methodtable 0xcd --type Foo --tasks --completed --fields --stats")]
    [InlineData(InspectionOperation.FinalizerQueue, "{}", "finalizequeue")]
    [InlineData(InspectionOperation.GcHandles, "{}", "gchandles")]
    [InlineData(InspectionOperation.MonitorLocks, "{\"allLocks\":true}", "syncblk -all")]
    [InlineData(InspectionOperation.Exception, "{\"threadIndex\":1,\"address\":\"ab\",\"nested\":true}", "~1s|!sos.printexception -nested 0xab")]
    [InlineData(InspectionOperation.Help, "{\"helpOperation\":\"GcRoot\"}", "help gcroot")]
    public void Every_admitted_operation_has_fixed_rendering(InspectionOperation operation, string json, string command)
        => Assert.Equal(operation == InspectionOperation.Modules || command.StartsWith('~') ? command : "!sos." + command,
            string.Join('|', Inspection.Create(operation, JsonDocument.Parse(json).RootElement).Commands));

    [Fact]
    public void Native_module_help_is_explicitly_unavailable_not_sent_to_sos()
        => Assert.Equal("native_modules_help_not_available_use_documented_lm_mapping",
            Assert.Throws<BoundaryException>(() => Inspection.Create(InspectionOperation.Help,
                JsonDocument.Parse("{\"helpOperation\":\"Modules\"}").RootElement)).Code);

    [Theory]
    [InlineData(InspectionOperation.Runtimes, "{\"path\":\"file\"}")]
    [InlineData(InspectionOperation.Runtimes, "{\"address\":null}")]
    [InlineData(InspectionOperation.Object, "{\"address\":\"1\",\"address\":\"2\"}")]
    [InlineData(InspectionOperation.Object, "{\"Address\":\"1\"}")]
    [InlineData(InspectionOperation.Object, "{\"address\":\"1;exit\"}")]
    [InlineData(InspectionOperation.Object, "{\"address\":\"0\"}")]
    [InlineData(InspectionOperation.Object, "{\"address\":\"10000000000000000\"}")]
    [InlineData(InspectionOperation.ManagedStacks, "{\"allThreads\":true,\"threadIndex\":1}")]
    [InlineData(InspectionOperation.ManagedStacks, "{\"threadIndex\":-1}")]
    [InlineData(InspectionOperation.Array, "{\"address\":\"1\",\"length\":0}")]
    [InlineData(InspectionOperation.Array, "{\"address\":\"1\",\"noFields\":true}")]
    [InlineData(InspectionOperation.ObjectsByType, "{\"typeFilter\":\"Foo -stat\"}")]
    [InlineData(InspectionOperation.ObjectsByType, "{\"typeFilter\":\"-stat\"}")]
    [InlineData(InspectionOperation.ObjectsByType, "{\"typeFilter\":\"Foo\\nexit\"}")]
    [InlineData(InspectionOperation.ObjectsByType, "{\"typeFilter\":\"Foo;.shell\"}")]
    [InlineData(InspectionOperation.ObjectsByType, "{\"typeFilter\":\"${alias}\"}")]
    [InlineData(InspectionOperation.Object, "{\"address\":\"@@masm(1)\"}")]
    [InlineData(InspectionOperation.Modules, "{\"command\":\".attach 1\"}")]
    [InlineData(InspectionOperation.Help, "{\"helpOperation\":\"Help\"}")]
    [InlineData(InspectionOperation.GcRoot, "{\"address\":\"1\",\"rootLimit\":0}")]
    [InlineData((InspectionOperation)999, "{}")]
    [InlineData(InspectionOperation.Runtimes, "[]")]
    public void Command_injection_unknown_duplicate_and_irrelevant_fields_fail_closed(InspectionOperation operation, string json)
        => Assert.Throws<BoundaryException>(() => Inspection.Create(operation, JsonDocument.Parse(json).RootElement));

    [Theory]
    [InlineData("../dump.dmp")] [InlineData("C:\\dump.dmp")] [InlineData("dump.dmp:stream")]
    [InlineData("/dump.dmp")] [InlineData("dump.dmp.")] [InlineData("dump.dmp ")]
    public void Input_child_names_reject_paths_aliases_and_streams(string name)
    {
        using var workspace = new TestWorkspace();
        Assert.Throws<BoundaryException>(() => SafePaths.Child(workspace.Root, name));
    }
}
