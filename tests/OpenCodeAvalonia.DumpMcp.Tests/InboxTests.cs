using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using OpenCodeAvalonia.DumpMcp;
using Xunit;

namespace OpenCodeAvalonia.DumpMcp.Tests;

public sealed class InboxTests
{
    [Fact]
    public void Discovery_unicode_metadata_pages_preserve_ids_and_cursor_within_client_envelope()
    {
        using var workspace = new TestWorkspace();
        for (var i = 0; i < 33; i++)
        {
            var directory = Bundle(workspace, i.ToString("D2"));
            var manifest = new BundleManifest(true, "dump.dmp", new string('漢', 80), new string('字', 80), new string('界', 160));
            File.WriteAllText(Path.Combine(directory, "ready.json"), JsonSerializer.Serialize(manifest, JsonDefaults.Options));
        }
        using var jobs = new JobService(workspace.Configuration);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        string? cursor = null;
        var pages = 0;
        do
        {
            var reply = new DumpTools(jobs).ListDumps(cursor);
            var text = Assert.IsType<ModelContextProtocol.Protocol.TextContentBlock>(Assert.Single(reply.Content)).Text;
            Assert.True(Encoding.UTF8.GetByteCount(text) <= 50 * 1024, $"Discovery text is {Encoding.UTF8.GetByteCount(text)} bytes");
            Assert.True(text.Split('\n').Length <= 2000);
            var page = JsonSerializer.Deserialize<DumpPage>(text, JsonDefaults.Options)!;
            foreach (var entry in page.Entries)
            {
                Assert.True(ids.Add(entry.DumpId));
                Assert.Equal(new string('漢', 80), entry.Label);
                Assert.Equal(new string('界', 160), entry.CaptureContext);
            }
            cursor = page.NextCursor;
            Assert.True(++pages <= 33);
        } while (cursor is not null);
        Assert.Equal(33, ids.Count);
    }

    [Fact]
    public void Operator_import_copies_valid_dump_and_publishes_completed_manifest_without_touching_source()
    {
        using var workspace = new TestWorkspace();
        var source = Path.Combine(workspace.Root, "own.dmp");
        var bytes = DumpBytes();
        File.WriteAllBytes(source, bytes);
        DumpImport.CopyCompletedDump(workspace.Configuration, source);
        Assert.Equal(bytes, File.ReadAllBytes(source));
        var inbox = new DumpInbox(workspace.Configuration);
        var entry = Assert.Single(inbox.List(null).Entries);
        Assert.Equal("Imported dump", entry.Label);
        using var lease = inbox.Acquire(entry.DumpId);
        Assert.NotEqual(source, lease.Path);
        Assert.Equal(bytes, File.ReadAllBytes(lease.Path));
    }

    [Fact]
    public void Import_and_admission_leave_format_and_runtime_support_to_the_debugger()
    {
        using var workspace = new TestWorkspace();
        var source = Path.Combine(workspace.Root, "own.core");
        File.WriteAllBytes(source, new byte[32]);
        DumpImport.CopyCompletedDump(workspace.Configuration, source);
        var inbox = new DumpInbox(workspace.Configuration);
        using var lease = inbox.Acquire(Assert.Single(inbox.List(null).Entries).DumpId);
        Assert.EndsWith(".core", lease.Path);
        Assert.True(File.Exists(source));
    }

    internal static byte[] DumpBytes()
    {
        var data = new byte[256];
        void U32(int offset, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(offset), value);
        U32(0, 0x504d444d); U32(8, 2); U32(12, 32);
        U32(32, 7); U32(36, 32); U32(40, 56);
        U32(44, 4); U32(48, 112); U32(52, 88);
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(56), 9); U32(76, 2);
        U32(88, 1); U32(112, 200);
        var name = Encoding.Unicode.GetBytes("C:\\coreclr.dll");
        U32(200, (uint)name.Length); name.CopyTo(data, 204);
        return data;
    }

    internal static string Bundle(TestWorkspace workspace, string name = "bundle")
    {
        var directory = Directory.CreateDirectory(Path.Combine(workspace.Configuration.Inbox, name)).FullName;
        File.WriteAllBytes(Path.Combine(directory, "dump.dmp"), DumpBytes());
        File.WriteAllText(Path.Combine(directory, "ready.json"), JsonSerializer.Serialize(new BundleManifest(true, "dump.dmp", "fixture"), JsonDefaults.Options));
        return directory;
    }

    [Fact]
    public void Discovery_pages_completed_bundles_and_changed_or_missing_selection_fails()
    {
        using var workspace = new TestWorkspace(new() { DiscoveryEntries = 1 });
        var directory = Bundle(workspace, "a");
        Bundle(workspace, "b");
        Directory.CreateDirectory(Path.Combine(workspace.Configuration.Inbox, "in-progress"));
        var inbox = new DumpInbox(workspace.Configuration);
        var first = inbox.List(null);
        var entry = Assert.Single(first.Entries);
        Assert.NotNull(first.NextCursor);
        Assert.Null(inbox.List(first.NextCursor).NextCursor);
        using (var lease = inbox.Acquire(entry.DumpId)) Assert.Equal(256, lease.Stream.Length);
        File.AppendAllText(Path.Combine(directory, "dump.dmp"), "changed");
        Assert.Equal("dump_changed", Assert.Throws<BoundaryException>(() => inbox.Acquire(entry.DumpId)).Code);
        File.Delete(Path.Combine(directory, "dump.dmp"));
        Assert.Equal("dump_missing_changed_or_in_use", Assert.Throws<BoundaryException>(() => inbox.Acquire(entry.DumpId)).Code);
        Assert.Throws<BoundaryException>(() => inbox.List("999"));
        Assert.Throws<BoundaryException>(() => inbox.List("-1"));
    }

    [Fact]
    public void Manifest_change_is_rejected_but_target_architecture_is_not_guessed()
    {
        using var workspace = new TestWorkspace();
        var directory = Bundle(workspace);
        var inbox = new DumpInbox(workspace.Configuration);
        var id = Assert.Single(inbox.List(null).Entries).DumpId;
        File.AppendAllText(Path.Combine(directory, "ready.json"), " ");
        Assert.Equal("bundle_changed_or_in_progress", Assert.Throws<BoundaryException>(() => inbox.Acquire(id)).Code);
        var bytes = DumpBytes(); bytes[56] = 0;
        File.WriteAllBytes(Path.Combine(directory, "dump.dmp"), bytes);
        id = Assert.Single(inbox.List(null).Entries).DumpId;
        using var lease = inbox.Acquire(id);
        Assert.Equal(bytes.Length, lease.Stream.Length);
    }

    [Fact]
    public void Symlink_bundle_is_not_discovered()
    {
        if (OperatingSystem.IsWindows()) return;
        using var workspace = new TestWorkspace();
        var directory = Bundle(workspace);
        var alias = Path.Combine(workspace.Configuration.Inbox, "alias");
        Directory.CreateSymbolicLink(alias, directory);
        try { Assert.Single(new DumpInbox(workspace.Configuration).List(null).Entries); }
        finally { Directory.Delete(alias); }
    }
}
