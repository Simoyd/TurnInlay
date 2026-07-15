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

    [Theory]
    [InlineData("\"\"")]
    [InlineData("relative-home")]
    [InlineData("../escaping-home")]
    [InlineData("/absolute/../traversal-home")]
    public void ExistingBunResolutionIgnoresUnsafeEnvironmentRoots(string unsafeRoot)
    {
        var observed = new List<string>();

        var resolved = Program.ResolveExistingBunPath(
            "\"\"",
            unsafeRoot,
            [unsafeRoot],
            path =>
            {
                observed.Add(path);
                return true;
            },
            []);

        Assert.Null(resolved);
        Assert.Empty(observed);
    }

    [Fact]
    public void ExistingBunResolutionIgnoresControlContainingRoots()
    {
        var resolved = Program.ResolveExistingBunPath(
            string.Empty,
            root + "\0escape",
            [root + "\nescape"],
            _ => true,
            []);

        Assert.Null(resolved);
    }

    [Fact]
    public void ExistingBunResolutionUsesOnlyNativeWindowsExecutableName()
    {
        var directory = Path.Combine(root, "windows-path");
        var observed = new List<string>();

        var resolved = Program.ResolveExistingBunPath(
            directory,
            null,
            [],
            path =>
            {
                observed.Add(path);
                return path.EndsWith("bun.cmd", StringComparison.OrdinalIgnoreCase);
            },
            [],
            isWindowsOverride: true);

        Assert.Null(resolved);
        Assert.Single(observed);
        Assert.EndsWith("bun.exe", observed[0], StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ExistingBunResolutionContinuesAfterNonRunnablePathShadow()
    {
        var shadowDirectory = CreateBun("shadow");
        var bunInstall = Path.Combine(root, "usable-install");
        var usableDirectory = CreateBun(Path.Combine("usable-install", "bin"));
        var expected = Path.Combine(usableDirectory, BunExecutableName);

        var resolved = Program.ResolveExistingBunPath(
            shadowDirectory,
            bunInstall,
            [],
            path => string.Equals(path, expected, StringComparison.Ordinal));

        Assert.Equal(expected, resolved);
    }

    [Fact]
    public void ExistingBunResolutionUsesInjectedSystemDirectoryAfterUserLocations()
    {
        var missingHome = Path.Combine(root, "missing-home");
        var systemDirectory = CreateBun("system-homebrew");
        var expected = Path.Combine(systemDirectory, BunExecutableName);

        var resolved = Program.ResolveExistingBunPath(
            string.Empty,
            null,
            [missingHome],
            File.Exists,
            [systemDirectory]);

        Assert.Equal(expected, resolved);
    }

    [Fact]
    public void SupportedSystemDirectoriesIncludePlatformHomebrewPrefix()
    {
        Assert.Contains(
            "/opt/homebrew/bin",
            Program.GetSupportedBunSystemDirectories(isWindows: false, isMacOS: true, isLinux: false));
        Assert.Contains(
            "/home/linuxbrew/.linuxbrew/bin",
            Program.GetSupportedBunSystemDirectories(isWindows: false, isMacOS: false, isLinux: true));
        Assert.Empty(Program.GetSupportedBunSystemDirectories(isWindows: true, isMacOS: false, isLinux: false));
    }

    [Fact]
    public void RunnableBunCheckRejectsNonExecutableUnixFile()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var path = Path.Combine(CreateBun("unix-mode"), BunExecutableName);
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        Assert.False(Program.IsRunnableBunExecutable(path));

        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        Assert.True(Program.IsRunnableBunExecutable(path));
    }

    [Fact]
    public void ProductionAccessCheckFallsBackAfterNonExecutableUnixShadow()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var shadowPath = Path.Combine(CreateBun("production-shadow"), BunExecutableName);
        File.SetUnixFileMode(shadowPath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        var bunInstall = Path.Combine(root, "production-install");
        var usablePath = Path.Combine(CreateBun(Path.Combine("production-install", "bin")), BunExecutableName);
        File.SetUnixFileMode(usablePath, UnixFileMode.UserRead | UnixFileMode.UserExecute);

        var resolved = Program.ResolveExistingBunPath(
            Path.GetDirectoryName(shadowPath),
            bunInstall,
            [],
            Program.IsRunnableBunExecutable,
            []);

        Assert.Equal(usablePath, resolved);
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
