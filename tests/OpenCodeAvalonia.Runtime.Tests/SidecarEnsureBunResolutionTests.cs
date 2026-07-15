using OpenCodeAvalonia.SidecarEnsure;
using Xunit;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class SidecarEnsureBunResolutionTests : IDisposable
{
    private readonly string root = Path.Combine(
        Path.GetTempPath(),
        "OpenCodeAvalonia",
        "sidecar-ensure-bun-resolution-tests",
        Guid.NewGuid().ToString("N"));

    [Fact]
    public void ExistingBunResolutionPrefersPath()
    {
        var pathDirectory = CreateBun("path");
        var bunInstall = Path.Combine(root, "bun-install");
        CreateBun(Path.Combine("bun-install", "bin"));

        var resolved = Program.ResolveExistingBunPath(
            pathDirectory,
            bunInstall,
            [],
            File.Exists);

        Assert.Equal(Path.Combine(pathDirectory, BunExecutableName), resolved);
    }

    [Fact]
    public void ExistingBunResolutionUsesBunInstallOutsidePath()
    {
        var bunInstall = Path.Combine(root, "bun-install");
        var expectedDirectory = CreateBun(Path.Combine("bun-install", "bin"));

        var resolved = Program.ResolveExistingBunPath(
            string.Empty,
            bunInstall,
            [],
            File.Exists);

        Assert.Equal(Path.Combine(expectedDirectory, BunExecutableName), resolved);
    }

    [Theory]
    [InlineData(".bun/bin")]
    [InlineData(".local/share/bun/bin")]
    public void ExistingBunResolutionUsesStandardUserInstallDirectories(string relativeDirectory)
    {
        var home = Path.Combine(root, "home");
        var segments = relativeDirectory.Split('/');
        var expectedDirectory = CreateBun(Path.Combine(["home", .. segments]));

        var resolved = Program.ResolveExistingBunPath(
            string.Empty,
            null,
            [home],
            File.Exists);

        Assert.Equal(Path.Combine(expectedDirectory, BunExecutableName), resolved);
    }

    [Fact]
    public void ExistingBunResolutionReturnsNullWhenNoSupportedInstallExists()
    {
        var resolved = Program.ResolveExistingBunPath(
            string.Empty,
            Path.Combine(root, "missing-install"),
            [Path.Combine(root, "missing-home")],
            path => path.StartsWith(root, StringComparison.Ordinal) && File.Exists(path));

        Assert.Null(resolved);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(root, recursive: true);
        }
        catch
        {
        }
    }

    private string CreateBun(string relativeDirectory)
    {
        var directory = Path.Combine(root, relativeDirectory);
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, BunExecutableName), "test");
        return directory;
    }

    private static string BunExecutableName => OperatingSystem.IsWindows() ? "bun.exe" : "bun";
}
