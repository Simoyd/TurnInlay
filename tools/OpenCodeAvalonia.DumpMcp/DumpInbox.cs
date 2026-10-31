using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace OpenCodeAvalonia.DumpMcp;

public sealed record BundleManifest(bool Complete, string Dump, string Label, string? SourceRevision = null, string? CaptureContext = null);
public sealed record DumpEntry(string DumpId, string Label, string? SourceRevision, string? CaptureContext, string Availability);
public sealed record DumpPage(DumpEntry[] Entries, string? NextCursor);
internal sealed record DumpSelection(string Path, FileIdentity Identity, FileIdentity ManifestIdentity, DumpEntry Entry);

public sealed class DumpLease(FileStream stream, FileStream manifest, string path) : IDisposable
{
    public FileStream Stream { get; } = stream;
    public string Path { get; } = path;
    public void Dispose() { Stream.Dispose(); manifest.Dispose(); }
}

public sealed class DumpInbox(ServerConfiguration config)
{
    private readonly object gate = new();
    private readonly Dictionary<string, DumpSelection> discovered = new(StringComparer.Ordinal);

    public DumpPage List(string? cursor)
    {
        lock (gate)
        {
            var offset = ParseCursor(cursor);
            SafePaths.Check(config.Inbox);
            var entries = new List<DumpEntry>();
            // Completed bundles are immediate child directories with a ready.json written last.
            foreach (var directory in Directory.EnumerateDirectories(config.Inbox).Order(StringComparer.Ordinal))
            {
                try
                {
                    SafePaths.Check(directory);
                    var manifestPath = SafePaths.Child(directory, "ready.json");
                    if (!File.Exists(manifestPath)) continue;
                    using var manifestFile = new FileStream(manifestPath, FileMode.Open, FileAccess.Read, FileShare.Read);
                    if (manifestFile.Length > 16 * 1024) continue;
                    var manifest = JsonSerializer.Deserialize<BundleManifest>(manifestFile, JsonDefaults.Options);
                    if (manifest is not { Complete: true } || !SafeMetadata(manifest.Label, 80) ||
                        !SafeMetadata(manifest.SourceRevision, 80) || !SafeMetadata(manifest.CaptureContext, 160)) continue;
                    var dump = SafePaths.Child(directory, manifest.Dump);
                    if (!string.Equals(Path.GetExtension(dump), ".dmp", StringComparison.OrdinalIgnoreCase)) continue;
                    using var file = new FileStream(dump, FileMode.Open, FileAccess.Read, FileShare.Read);
                    var identity = FileIdentity.Read(file);
                    var id = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(dump + "\n" + identity)))[..32];
                    var entry = new DumpEntry(id, manifest.Label, manifest.SourceRevision, manifest.CaptureContext, "available");
                    discovered[id] = new(dump, identity, FileIdentity.Read(manifestFile), entry);
                    entries.Add(entry);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or BoundaryException)
                {
                    // Do not leak paths or partially written bundle metadata. Only admissible bundles are listed.
                }
            }
            if (offset > entries.Count) throw new BoundaryException("invalid_discovery_cursor");
            var page = entries.Skip(offset).Take(config.Limits.DiscoveryEntries).ToArray();
            return new(page, offset + page.Length < entries.Count ? (offset + page.Length).ToString(System.Globalization.CultureInfo.InvariantCulture) : null);
        }
    }

    public DumpLease Acquire(string id)
    {
        lock (gate)
        {
            SafePaths.Id(id);
            if (!discovered.TryGetValue(id, out var selection)) throw new BoundaryException("unknown_dump_list_first");
            FileStream? file = null;
            FileStream? manifest = null;
            try
            {
                SafePaths.Check(selection.Path);
                CheckBundle(Path.GetDirectoryName(selection.Path)!);
                manifest = new FileStream(SafePaths.Child(Path.GetDirectoryName(selection.Path)!, "ready.json"), FileMode.Open, FileAccess.Read, FileShare.Read);
                if (FileIdentity.Read(manifest) != selection.ManifestIdentity) throw new BoundaryException("bundle_changed_or_in_progress");
                file = new FileStream(selection.Path, FileMode.Open, FileAccess.Read, FileShare.Read);
                if (FileIdentity.Read(file) != selection.Identity) throw new BoundaryException("dump_changed");
                VerifyTarget(file);
                file.Position = 0;
                return new(file, manifest, selection.Path);
            }
            catch (BoundaryException) { file?.Dispose(); manifest?.Dispose(); throw; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                file?.Dispose();
                manifest?.Dispose();
                throw new BoundaryException("dump_missing_changed_or_in_use");
            }
        }
    }

    private static void CheckBundle(string directory)
    {
        PrivateFiles.RequirePrivate(directory);
        foreach (var entry in Directory.EnumerateFileSystemEntries(directory))
        {
            PrivateFiles.RequirePrivate(entry);
            if (Directory.Exists(entry)) CheckBundle(entry);
        }
    }

    private static bool SafeMetadata(string? text, int length) => text is null ||
        (text.Length <= length && !text.Any(char.IsControl) && !text.Contains('\\') && !text.Contains('/'));

    private static int ParseCursor(string? cursor) => cursor is null ? 0 :
        int.TryParse(cursor, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var n) && n >= 0
            ? n : throw new BoundaryException("invalid_discovery_cursor");

    internal static void VerifyTarget(FileStream file)
    {
        // MINIDUMP_HEADER, SystemInfoStream and ModuleListStream: reject non-Windows/x64/CoreCLR
        // before loading any target DAC. Bounds derive from the actual file, not a dump-size policy.
        byte[] Read(long offset, int count)
        {
            if (offset < 0 || count < 0 || offset > file.Length - count) throw new BoundaryException("invalid_minidump");
            var buffer = new byte[count];
            file.Position = offset;
            file.ReadExactly(buffer);
            return buffer;
        }
        var header = Read(0, 32);
        if (BinaryPrimitives.ReadUInt32LittleEndian(header) != 0x504d444d) throw new BoundaryException("unsupported_dump_format");
        var streams = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(8));
        var directory = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(12));
        if ((long)streams * 12 > file.Length - directory) throw new BoundaryException("invalid_minidump");
        bool platform = false, coreclr = false;
        for (long i = 0; i < streams; i++)
        {
            var entry = Read(directory + i * 12, 12);
            var type = BinaryPrimitives.ReadUInt32LittleEndian(entry);
            var size = BinaryPrimitives.ReadUInt32LittleEndian(entry.AsSpan(4));
            var rva = BinaryPrimitives.ReadUInt32LittleEndian(entry.AsSpan(8));
            if ((long)rva + size > file.Length) throw new BoundaryException("invalid_minidump");
            if (type == 7 && size >= 32)
            {
                var system = Read(rva, 32);
                platform = BinaryPrimitives.ReadUInt16LittleEndian(system) == 9 && BinaryPrimitives.ReadUInt32LittleEndian(system.AsSpan(20)) == 2;
            }
            if (type == 4 && size >= 4)
            {
                var modules = BinaryPrimitives.ReadUInt32LittleEndian(Read(rva, 4));
                if ((long)modules * 108 + 4 > size) throw new BoundaryException("invalid_minidump");
                for (long m = 0; m < modules; m++)
                {
                    var module = Read(rva + 4 + m * 108, 108);
                    var nameRva = BinaryPrimitives.ReadUInt32LittleEndian(module.AsSpan(20));
                    var bytes = BinaryPrimitives.ReadUInt32LittleEndian(Read(nameRva, 4));
                    // Only need the fixed basename suffix, not an unbounded target string allocation.
                    const string suffix = "coreclr.dll";
                    if (bytes >= suffix.Length * 2 && bytes % 2 == 0)
                    {
                        var tail = Encoding.Unicode.GetString(Read((long)nameRva + 4 + bytes - suffix.Length * 2, suffix.Length * 2));
                        var boundary = bytes == suffix.Length * 2 || Encoding.Unicode.GetString(Read((long)nameRva + 4 + bytes - suffix.Length * 2 - 2, 2)) is "\\" or "/";
                        if (boundary && string.Equals(tail, suffix, StringComparison.OrdinalIgnoreCase)) coreclr = true;
                    }
                }
            }
        }
        if (!platform || !coreclr) throw new BoundaryException("unsupported_target_requires_windows_x64_coreclr");
    }
}
