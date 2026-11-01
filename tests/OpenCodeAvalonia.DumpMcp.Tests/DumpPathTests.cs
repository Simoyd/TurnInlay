using System.Text.Json;
using System.Text.Json.Nodes;
using OpenCodeAvalonia.DumpMcp;
using Xunit;

namespace OpenCodeAvalonia.DumpMcp.Tests;

public sealed class DumpPathTests
{
    [Fact]
    public void Direct_acquisition_needs_no_manifest_or_format_guess_and_allows_independent_readers()
    {
        using var workspace = new TestWorkspace();
        var path = workspace.Dump("a different 漢字 😀.core");
        using var first = DumpLease.Open(path);
        using var second = DumpLease.Open(path, first.Identity);
        Assert.Equal(first.Identity, second.Identity);
        Assert.NotSame(first.Stream, second.Stream);
        Assert.Equal(new byte[256], File.ReadAllBytes(path));
        Assert.Single(Directory.GetFiles(workspace.Root));
        Assert.Throws<BoundaryException>(() => DumpLease.Open(workspace.Root));
        Assert.Throws<BoundaryException>(() => DumpLease.Open("relative.dmp"));
    }

    [Theory]
    [InlineData(@"C:\captures\dump.dmp")]
    [InlineData(@"D:\dump café 漢字 😀.dmp")]
    [InlineData(@"\\?\C:\long\dump.dmp")]
    public void Windows_local_path_syntax_accepts_ordinary_and_extended_dos_files(string path)
        => DumpLease.CheckWindowsLocalPath(path);

    [Theory]
    [InlineData(@"\\server\share\dump.dmp")]
    [InlineData(@"\\?\UNC\server\share\dump.dmp")]
    [InlineData(@"\\.\PhysicalDrive0")]
    [InlineData(@"\\.\pipe\input")]
    [InlineData(@"C:\dump.dmp:stream")]
    [InlineData(@"C:relative.dmp")]
    [InlineData(@"C:\NUL")]
    [InlineData(@"C:\con.txt")]
    public void Windows_local_path_syntax_rejects_network_devices_and_streams(string path)
        => Assert.Throws<BoundaryException>(() => DumpLease.CheckWindowsLocalPath(path));

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Existing_settings_ignore_only_retired_fields_and_preserve_explicit_limits(bool alternateCase)
    {
        using var workspace = new TestWorkspace();
        var node = JsonSerializer.SerializeToNode(workspace.Configuration, JsonDefaults.Options)!.AsObject();
        var limits = node["limits"]!.AsObject();
        limits.Remove("idleSeconds");
        limits.Remove("maxSessions");
        limits["retainedResults"] = 8;
        limits["discoveryEntries"] = 2;
        limits[alternateCase ? "DeadlineSeconds" : "deadlineSeconds"] = 600;
        node[alternateCase ? "Inbox" : "inbox"] = "Z:\\missing-old-inbox";
        if (alternateCase) { node.Remove("limits"); node["Limits"] = limits; }
        var path = Path.Combine(workspace.Configuration.StateRoot, "server.json");
        var original = node.ToJsonString();
        File.WriteAllText(path, original);
        var configuration = ServerConfiguration.Load(path);
        Assert.Equal(900, configuration.Limits.IdleSeconds);
        Assert.Equal(8, configuration.Limits.MaxSessions);
        Assert.Equal(8, configuration.Limits.RetainedResults);
        Assert.Equal(2, configuration.Limits.DiscoveryEntries);
        Assert.Equal(original, File.ReadAllText(path));
        node["arbitraryUnknownField"] = "still rejected";
        File.WriteAllText(path, node.ToJsonString());
        Assert.Throws<JsonException>(() => ServerConfiguration.Load(path));
    }

    [Fact]
    public void Starter_shaped_settings_pick_up_new_defaults_without_rewriting_existing_file()
    {
        using var workspace = new TestWorkspace();
        var path = Path.Combine(workspace.Configuration.StateRoot, "server.json");
        var original = JsonSerializer.Serialize(new
        {
            workspace.Configuration.BindAddress, workspace.Configuration.AllowedPeer,
            workspace.Configuration.Port, workspace.Configuration.StateRoot, inbox = "not-used"
        }, JsonDefaults.Options);
        File.WriteAllText(path, original);
        var config = ServerConfiguration.Load(path);
        Assert.Equal(16, config.Limits.RetainedResults);
        Assert.Equal(900, config.Limits.IdleSeconds);
        Assert.Equal(original, File.ReadAllText(path));
    }
}
