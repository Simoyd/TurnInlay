using System.Text.Json;

namespace OpenCodeAvalonia.DumpMcp;

// Operator-local startup action, intentionally absent from the MCP tool surface.
public static class DumpImport
{
    public static void CopyCompletedDump(ServerConfiguration configuration, string source)
    {
        configuration.Validate();
        SafePaths.Check(source);
        if (!string.Equals(Path.GetExtension(source), ".dmp", StringComparison.OrdinalIgnoreCase))
            throw new BoundaryException("import_requires_dmp");
        using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read);
        var identity = FileIdentity.Read(input);
        DumpInbox.VerifyTarget(input);
        input.Position = 0;
        var directory = SafePaths.Child(configuration.Inbox, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        PrivateFiles.RequirePrivate(directory);
        // Copy rather than moving or editing the operator's original. An interrupted import has
        // no ready.json and is not discoverable; it is retained, never recursively swept.
        using (var output = new FileStream(SafePaths.Child(directory, "dump.dmp"), FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            input.CopyTo(output);
            output.Flush(true);
        }
        if (FileIdentity.Read(input) != identity) throw new BoundaryException("import_source_changed");
        var manifest = new BundleManifest(true, "dump.dmp", "Imported dump", CaptureContext: "Operator startup import");
        using var ready = new FileStream(SafePaths.Child(directory, "ready.json"), FileMode.CreateNew, FileAccess.Write, FileShare.None);
        JsonSerializer.Serialize(ready, manifest, JsonDefaults.Options);
        ready.Flush(true);
    }
}
