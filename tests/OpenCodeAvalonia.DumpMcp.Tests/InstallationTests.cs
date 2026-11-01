using System.Buffers.Binary;
using System.Reflection.PortableExecutable;
using OpenCodeAvalonia.DumpMcp;
using Xunit;

namespace OpenCodeAvalonia.DumpMcp.Tests;

public sealed class InstallationTests
{
    [Fact]
    public void Sos_selection_uses_the_current_users_standard_install_not_service_state()
    {
        using var workspace = new TestWorkspace();
        var expected = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".dotnet", "sos", "sos.dll");
        Assert.Equal(expected, workspace.Configuration.SosPath);
        Assert.Equal(expected, (workspace.Configuration with { StateRoot = Path.Combine(workspace.Root, "other-state") }).SosPath);
        // The parent's absolute selection enters the command before the worker's home is scrubbed.
        var commands = AnalyzerRunner.Setup(workspace.Configuration.SosPath, workspace.Root, workspace.Root);
        Assert.Contains(".load \"" + expected + "\"", commands);
    }

    [Fact]
    public void Installed_x64_files_need_no_package_cache_stamp_or_pinned_version_and_are_not_modified()
    {
        using var workspace = new TestWorkspace();
        var (cdb, sos) = InstalledFiles(workspace);
        var before = File.ReadAllBytes(sos);
        AnalyzerRunner.ValidateInstallationFiles(cdb, sos);
        Assert.Equal(before, File.ReadAllBytes(sos));
        Assert.Single(Directory.GetFiles(Path.GetDirectoryName(sos)!));
        Assert.False(Directory.Exists(Path.Combine(workspace.Configuration.StateRoot, "sos-package")));
        Assert.False(File.Exists(Path.Combine(Path.GetDirectoryName(sos)!, "payload-version")));
        using var store = new ResultStore(workspace.Configuration);
        var result = store.Create("installed-sos");
        Assert.Equal("cdb-stock-sos", result.Receipt.Backend);
        Assert.StartsWith("not_assessed;", result.Receipt.ExtensionIdentity);
    }

    [Theory]
    [InlineData("cdb.exe", "cdb_missing_install_debugging_tools_x64")]
    [InlineData("dbgeng.dll", "dbgeng_missing_selected_cdb_toolset")]
    [InlineData("sos.dll", "sos_missing_install_for_current_user")]
    public void Missing_installed_dependency_reports_which_prerequisite_is_absent(string name, string failure)
    {
        using var workspace = new TestWorkspace();
        var (cdb, sos) = InstalledFiles(workspace);
        File.Delete(name == "sos.dll" ? sos : Path.Combine(Path.GetDirectoryName(cdb)!, name));
        Assert.Equal(failure, Assert.Throws<BoundaryException>(() => AnalyzerRunner.ValidateInstallationFiles(cdb, sos)).Code);
    }

    [Theory]
    [InlineData("cdb.exe")]
    [InlineData("dbgeng.dll")]
    [InlineData("sos.dll")]
    public void Wrong_architecture_is_still_rejected_for_every_installed_dependency(string name)
    {
        using var workspace = new TestWorkspace();
        var (cdb, sos) = InstalledFiles(workspace);
        File.WriteAllBytes(name == "sos.dll" ? sos : Path.Combine(Path.GetDirectoryName(cdb)!, name), Image(Machine.I386));
        Assert.Equal("backend_x64_required", Assert.Throws<BoundaryException>(() => AnalyzerRunner.ValidateInstallationFiles(cdb, sos)).Code);
    }

    private static (string Cdb, string Sos) InstalledFiles(TestWorkspace workspace)
    {
        var debugger = Directory.CreateDirectory(Path.Combine(workspace.Root, "debugger")).FullName;
        var extension = Directory.CreateDirectory(Path.Combine(workspace.Root, "user", ".dotnet", "sos")).FullName;
        var cdb = Path.Combine(debugger, "cdb.exe");
        var sos = Path.Combine(extension, "sos.dll");
        foreach (var path in new[] { cdb, Path.Combine(debugger, "dbgeng.dll"), sos }) File.WriteAllBytes(path, Image(Machine.Amd64));
        return (cdb, sos);
    }

    private static byte[] Image(Machine machine)
    {
        // A non-executable test copy with a controlled COFF architecture. No native build,
        // runtime loading or Windows analyzer behavior is claimed by these file checks.
        var bytes = File.ReadAllBytes(typeof(Program).Assembly.Location);
        using var pe = new PEReader(new MemoryStream(bytes));
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(pe.PEHeaders.CoffHeaderStartOffset), (ushort)machine);
        return bytes;
    }
}
