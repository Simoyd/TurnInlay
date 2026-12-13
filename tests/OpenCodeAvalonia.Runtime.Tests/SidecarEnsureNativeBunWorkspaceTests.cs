using System.Formats.Tar;
using System.Security.Cryptography;
using System.Text;
using OpenCodeAvalonia.SidecarEnsure;
using Xunit;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class SidecarEnsureNativeBunWorkspaceTests : IDisposable
{
    private readonly string root;

    public SidecarEnsureNativeBunWorkspaceTests()
    {
        root = Path.Combine(Path.GetTempPath(), "OpenCodeAvalonia", "sidecar-ensure-native-bun-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
    }

    [Fact]
    public async Task ColdNativeBuildExportsExactGitlinkNormalizesBeforeFrozenBunAndLeavesCheckoutUntouched()
    {
        using var repo = FakeRepo.Create(root);
        using var environment = TestEnvironment.Create(root);
        var before = repo.SnapshotSelectedCheckout();
        var runner = new RecordingRunner(repo);

        var exitCode = await RunAsync(repo, runner, Path.Combine(root, "app"));

        Assert.Equal(0, exitCode);
        var archive = Assert.Single(runner.Requests.Where(IsGitArchive));
        Assert.Equal(["archive", "--format=tar", "--output"], archive.Arguments.Take(3));
        Assert.Equal(FakeRepo.ParentGitlink, archive.Arguments[^1]);
        Assert.Equal(repo.UpstreamRoot, archive.WorkingDirectory);
        var install = Assert.Single(runner.InstallRequests);
        Assert.Equal(["install", "--frozen-lockfile", "--ignore-scripts"], install.Arguments);
        Assert.NotEqual(repo.UpstreamRoot, install.WorkingDirectory);
        Assert.StartsWith(Path.Combine(repo.Root, "artifacts", "opencode-sidecars", "dev", "native-build-inputs"), install.WorkingDirectory, StringComparison.Ordinal);
        Assert.Equal(0, runner.NormalizationVisibleAtInstallFailures);
        Assert.True(runner.SafeSymlinkVisibleAtInstall);
        Assert.True(runner.ExecutableModeVisibleAtInstall);
        Assert.False(File.Exists(Path.Combine(install.WorkingDirectory, FakeRepo.UntrackedSentinelName)));
        var build = Assert.Single(runner.BunRequests.Where(static request =>
            request.Arguments.SequenceEqual(["run", "build", "--skip-install", "--skip-web-ui"], StringComparer.Ordinal)));
        Assert.NotNull(build.Environment);
        Assert.StartsWith(
            Path.GetDirectoryName(build.FilePath) + Path.PathSeparator,
            build.Environment!["PATH"],
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
        Assert.Equal(OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion, build.Environment["OPENCODE_VERSION"]);
        Assert.Equal("linux-x64-baseline", build.Environment["OPENCODE_TARGET"]);
        Assert.Equal(before, repo.SnapshotSelectedCheckout());
        Assert.Equal(["archive", "install", "build"], runner.Order);
    }

    [Fact]
    public void FakeGitArchiveExposesExpectedDotNetGlobalHeaderShape()
    {
        using var repo = FakeRepo.Create(root);
        var archivePath = Path.Combine(root, "shape.tar");
        repo.WriteArchive(archivePath, ArchiveVariant.Valid);

        using var archive = File.OpenRead(archivePath);
        using var reader = new TarReader(archive);
        var entry = Assert.IsType<PaxGlobalExtendedAttributesTarEntry>(reader.GetNextEntry());

        Assert.Equal(TarEntryType.GlobalExtendedAttributes, entry.EntryType);
        Assert.Equal("pax_global_header", entry.Name);
        Assert.Equal(new Dictionary<string, string> { ["comment"] = FakeRepo.ParentGitlink }, entry.GlobalExtendedAttributes);
    }

    [Fact]
    public async Task NativeBuildFailureStillLeavesSelectedCheckoutUntouched()
    {
        using var repo = FakeRepo.Create(root);
        using var environment = TestEnvironment.Create(root);
        var before = repo.SnapshotSelectedCheckout();
        var runner = new RecordingRunner(repo) { FailBuild = true };

        var exitCode = await RunAsync(repo, runner, Path.Combine(root, "app"));

        Assert.Equal(1, exitCode);
        Assert.Single(runner.InstallRequests);
        Assert.Equal(before, repo.SnapshotSelectedCheckout());
        Assert.Equal(0, runner.NormalizationVisibleAtInstallFailures);
    }

    [Theory]
    [InlineData(ArchiveVariant.Duplicate)]
    [InlineData(ArchiveVariant.Traversal)]
    [InlineData(ArchiveVariant.Absolute)]
    [InlineData(ArchiveVariant.EscapingSymlink)]
    [InlineData(ArchiveVariant.UnsupportedSpecial)]
    [InlineData(ArchiveVariant.WrongGlobalComment)]
    [InlineData(ArchiveVariant.MissingGlobalHeader)]
    [InlineData(ArchiveVariant.DuplicateGlobalHeader)]
    [InlineData(ArchiveVariant.UnexpectedGlobalAttribute)]
    [InlineData(ArchiveVariant.LocalExtendedHeader)]
    public async Task UnsafeTrackedArchiveStopsBeforeBunAndLeavesCheckoutUntouched(ArchiveVariant variant)
    {
        using var repo = FakeRepo.Create(root);
        using var environment = TestEnvironment.Create(root);
        var before = repo.SnapshotSelectedCheckout();
        var runner = new RecordingRunner(repo) { ArchiveVariant = variant };

        var exitCode = await RunAsync(repo, runner, Path.Combine(root, "app"));

        Assert.Equal(1, exitCode);
        Assert.Empty(runner.InstallRequests);
        Assert.Empty(runner.BunRequests);
        Assert.Equal(before, repo.SnapshotSelectedCheckout());
    }

    [Fact]
    public async Task GitlinkExportSourceDriftStopsBeforeBun()
    {
        using var repo = FakeRepo.Create(root);
        using var environment = TestEnvironment.Create(root);
        var before = repo.SnapshotSelectedCheckout();
        var runner = new RecordingRunner(repo) { ArchiveVariant = ArchiveVariant.SourceDrift };

        var exitCode = await RunAsync(repo, runner, Path.Combine(root, "app"));

        Assert.Equal(1, exitCode);
        Assert.Empty(runner.InstallRequests);
        Assert.Empty(runner.BunRequests);
        Assert.Equal(before, repo.SnapshotSelectedCheckout());
    }

    [Fact]
    public async Task ArchivePathReplacementAfterValidationCannotChangeExtractedBytes()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using var repo = FakeRepo.Create(root);
        using var environment = TestEnvironment.Create(root);
        var runner = new RecordingRunner(repo) { ReplaceArchiveAfterValidation = true };

        var exitCode = await RunAsync(repo, runner, Path.Combine(root, "app"));

        Assert.Equal(0, exitCode);
        Assert.Single(runner.InstallRequests);
        Assert.Equal(0, runner.NormalizationVisibleAtInstallFailures);
    }

    [Fact]
    public async Task WarmAppLocalShortcutDoesNotMaterializeNativeWorkspaceAgain()
    {
        using var repo = FakeRepo.Create(root);
        using var environment = TestEnvironment.Create(root);
        var target = Path.Combine(root, "app");
        var coldRunner = new RecordingRunner(repo);
        Assert.Equal(0, await RunAsync(repo, coldRunner, target));

        var warmRunner = new RecordingRunner(repo);
        Assert.Equal(0, await RunAsync(repo, warmRunner, target));

        Assert.Single(coldRunner.Requests.Where(IsGitArchive));
        Assert.DoesNotContain(warmRunner.Requests, IsGitArchive);
        Assert.Empty(warmRunner.InstallRequests);
    }

    [Fact]
    public async Task LinkedOwnedRootIsRejectedWithoutDeletingExternalContent()
    {
        using var repo = FakeRepo.Create(root);
        using var environment = TestEnvironment.Create(root);
        var nativeInputsParent = Path.Combine(repo.Root, "artifacts", "opencode-sidecars", "dev");
        var external = Path.Combine(root, "external-native-inputs");
        Directory.CreateDirectory(nativeInputsParent);
        Directory.CreateDirectory(external);
        var marker = Path.Combine(external, "keep.txt");
        File.WriteAllText(marker, "keep", Encoding.UTF8);
        Directory.CreateSymbolicLink(Path.Combine(nativeInputsParent, "native-build-inputs"), external);
        var runner = new RecordingRunner(repo);

        var exitCode = await RunAsync(repo, runner, Path.Combine(root, "app"));

        Assert.Equal(1, exitCode);
        Assert.True(File.Exists(marker));
        Assert.Empty(runner.InstallRequests);
        Assert.Empty(runner.BunRequests);
        Assert.DoesNotContain(runner.Requests, IsGitArchive);
    }

    [Theory]
    [InlineData("artifacts")]
    [InlineData("artifacts/opencode-sidecars")]
    [InlineData("artifacts/opencode-sidecars/dev")]
    public async Task LinkedEnsureLockAncestorIsRejectedBeforeTargetOrBunMutation(string linkedComponent)
    {
        using var repo = FakeRepo.Create(root);
        using var environment = TestEnvironment.Create(root);
        var external = Path.Combine(root, "external-lock-target", linkedComponent.Replace('/', '-'));
        Directory.CreateDirectory(external);
        var marker = Path.Combine(external, "keep.txt");
        File.WriteAllText(marker, "keep", Encoding.UTF8);

        var linkedPath = linkedComponent.Split('/').Aggregate(repo.Root, static (current, component) => Path.Combine(current, component));
        Directory.CreateDirectory(Path.GetDirectoryName(linkedPath)!);
        Directory.CreateSymbolicLink(linkedPath, external);
        var runner = new RecordingRunner(repo);

        var exitCode = await RunAsync(repo, runner, Path.Combine(root, "app"));

        Assert.Equal(1, exitCode);
        Assert.True(File.Exists(marker));
        var linkedSegments = linkedComponent.Split('/');
        var targetLockPath = new[] { "artifacts", "opencode-sidecars", "dev" }
            .Skip(linkedSegments.Length)
            .Append(".ensure.lock")
            .Aggregate(external, static (current, component) => Path.Combine(current, component));
        Assert.False(File.Exists(targetLockPath));
        Assert.Empty(runner.BunRequests);
        Assert.DoesNotContain(runner.Requests, IsGitArchive);
    }

    public void Dispose()
    {
        ResetHooks();
        try
        {
            Directory.Delete(root, recursive: true);
        }
        catch
        {
        }
    }

    private static async Task<int> RunAsync(FakeRepo repo, RecordingRunner runner, string target)
    {
        Program.ProcessRunnerForTesting = runner.RunAsync;
        Program.ExactGitObjectReaderForTesting = runner.ReadExactGitObjectAsync;
        Program.CurrentRuntimeIdentifierForTesting = () => "linux-x64";
        Program.IsWindowsHostForTesting = () => false;
        if (runner.ReplaceArchiveAfterValidation)
        {
            Program.AfterTrackedArchiveValidationForTesting = archivePath =>
            {
                var replacement = archivePath + ".replacement";
                repo.WriteArchive(replacement, ArchiveVariant.SourceDrift);
                File.Move(replacement, archivePath, overwrite: true);
            };
        }
        try
        {
            return await Program.Main(["--target-dir", target, "--repo-root", repo.Root]);
        }
        finally
        {
            ResetHooks();
        }
    }

    private static void ResetHooks()
    {
        Program.ProcessRunnerForTesting = null;
        Program.ExactGitObjectReaderForTesting = null;
        Program.BeforeWindowsInstallStateCleanupForTesting = null;
        Program.AfterTrackedArchiveValidationForTesting = null;
        Program.CurrentRuntimeIdentifierForTesting = null;
        Program.IsWindowsHostForTesting = null;
        Program.TempPathForTesting = null;
        Program.WindowsRootForTesting = null;
        Program.WslExecutableExistsForTesting = null;
    }

    private static bool IsGitArchive(ProcessRequest request) =>
        Path.GetFileNameWithoutExtension(request.FilePath).Equals("git", StringComparison.OrdinalIgnoreCase)
        && request.Arguments.Count > 0
        && string.Equals(request.Arguments[0], "archive", StringComparison.Ordinal);

    public enum ArchiveVariant
    {
        Valid,
        Duplicate,
        Traversal,
        Absolute,
        EscapingSymlink,
        UnsupportedSpecial,
        SourceDrift,
        WrongGlobalComment,
        MissingGlobalHeader,
        DuplicateGlobalHeader,
        UnexpectedGlobalAttribute,
        LocalExtendedHeader,
    }

    private sealed class RecordingRunner
    {
        internal RecordingRunner(FakeRepo repo) => Repo = repo;

        internal FakeRepo Repo { get; }
        internal ArchiveVariant ArchiveVariant { get; init; }
        internal bool FailBuild { get; init; }
        internal bool ReplaceArchiveAfterValidation { get; init; }
        internal List<ProcessRequest> Requests { get; } = [];
        internal List<ProcessRequest> InstallRequests { get; } = [];
        internal IEnumerable<ProcessRequest> BunRequests => Requests.Where(static request =>
            Path.GetFileNameWithoutExtension(request.FilePath).Equals("bun", StringComparison.OrdinalIgnoreCase));
        internal List<string> Order { get; } = [];
        internal int NormalizationVisibleAtInstallFailures { get; private set; }
        internal bool SafeSymlinkVisibleAtInstall { get; private set; }
        internal bool ExecutableModeVisibleAtInstall { get; private set; }

        internal Task<ProcessResult> RunAsync(ProcessRequest request)
        {
            Requests.Add(request);
            if (Path.GetFileNameWithoutExtension(request.FilePath).Equals("git", StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(HandleGit(request));
            }

            if (Path.GetFileNameWithoutExtension(request.FilePath).Equals("bun", StringComparison.OrdinalIgnoreCase))
            {
                if (request.Arguments.SequenceEqual(["--version"], StringComparer.Ordinal))
                {
                    return Task.FromResult(Success("1.3.14\n"));
                }

                if (request.Arguments.SequenceEqual(["install", "--frozen-lockfile", "--ignore-scripts"], StringComparer.Ordinal))
                {
                    Order.Add("install");
                    InstallRequests.Add(request);
                    var manifest = File.ReadAllText(Path.Combine(request.WorkingDirectory, "packages", "cli", "package.json"));
                    var bunLock = File.ReadAllText(Path.Combine(request.WorkingDirectory, "bun.lock"));
                    if (!manifest.Contains(FakeRepo.SelectedRequest, StringComparison.Ordinal)
                        || manifest.Contains(FakeRepo.SourceRequest, StringComparison.Ordinal)
                        || !bunLock.Contains(FakeRepo.SelectedRequest, StringComparison.Ordinal)
                        || bunLock.Contains(FakeRepo.SourceRequest, StringComparison.Ordinal))
                    {
                        NormalizationVisibleAtInstallFailures++;
                    }

                    var safeLink = Path.Combine(request.WorkingDirectory, "build-link.ts");
                    SafeSymlinkVisibleAtInstall = File.GetAttributes(safeLink).HasFlag(FileAttributes.ReparsePoint)
                        && File.ReadAllText(safeLink) == "build source";
                    ExecutableModeVisibleAtInstall = OperatingSystem.IsWindows()
                        || File.GetUnixFileMode(Path.Combine(request.WorkingDirectory, "packages", "cli", "script", "build.ts"))
                            .HasFlag(UnixFileMode.UserExecute);
                    return Task.FromResult(Success(string.Empty));
                }

                if (request.Arguments.SequenceEqual(["run", "build", "--skip-install", "--skip-web-ui"], StringComparer.Ordinal))
                {
                    Order.Add("build");
                    if (FailBuild)
                    {
                        return Task.FromResult(new ProcessResult(1, string.Empty, "build failed"));
                    }

                    var built = Path.Combine(request.WorkingDirectory, "dist", "cli-linux-x64-baseline", "bin", "opencode");
                    Directory.CreateDirectory(Path.GetDirectoryName(built)!);
                    File.WriteAllText(built, "fake executable", Encoding.UTF8);
                    return Task.FromResult(Success(string.Empty));
                }
            }

            if (request.Arguments.SequenceEqual(["--version"], StringComparer.Ordinal))
            {
                return Task.FromResult(Success(OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion + "\n"));
            }

            return Task.FromResult(Success(string.Empty));
        }

        internal Task<byte[]> ReadExactGitObjectAsync(ProcessRequest request, string relativePath)
        {
            Requests.Add(request);
            Assert.Equal(["cat-file", "blob", $"{FakeRepo.ParentGitlink}:{relativePath}"], request.Arguments);
            return Task.FromResult(Repo.ReadTrackedObject(relativePath));
        }

        private ProcessResult HandleGit(ProcessRequest request)
        {
            if (request.Arguments.SequenceEqual(["rev-parse", "--show-toplevel"], StringComparer.Ordinal))
            {
                return Success(Repo.Root + "\n");
            }

            if (request.Arguments.SequenceEqual(["rev-parse", "HEAD:upstream/opencode"], StringComparer.Ordinal)
                || request.Arguments.SequenceEqual(["rev-parse", "HEAD"], StringComparer.Ordinal))
            {
                return Success(FakeRepo.ParentGitlink + "\n");
            }

            if (request.Arguments.SequenceEqual(["status", "--porcelain", "--untracked-files=no"], StringComparer.Ordinal)
                || request.Arguments.Contains("submodule", StringComparer.Ordinal))
            {
                return Success(string.Empty);
            }

            if (IsGitArchive(request))
            {
                Order.Add("archive");
                var outputIndex = request.Arguments.ToList().IndexOf("--output");
                Repo.WriteArchive(request.Arguments[outputIndex + 1], ArchiveVariant);
                return Success(string.Empty);
            }

            return Success(string.Empty);
        }

        private static ProcessResult Success(string output) => new(0, output, string.Empty);
    }

    private sealed class FakeRepo : IDisposable
    {
        internal const string ParentGitlink = "1111111111111111111111111111111111111111"; // Synthetic exact-object fixture, not an operational source pin.
        internal const string SourceRequest = "github:anomalyco/ghostty-web#main";
        internal const string SelectedRequest = "github:anomalyco/ghostty-web#20bd361";
        internal const string UntrackedSentinelName = "UNTRACKED-SENTINEL.txt";
        private readonly Dictionary<string, byte[]> trackedFiles = new(StringComparer.Ordinal);

        private FakeRepo(string root) => Root = root;

        internal string Root { get; }
        internal string UpstreamRoot => Path.Combine(Root, "upstream", "opencode");

        internal static FakeRepo Create(string parent)
        {
            var repo = new FakeRepo(Path.Combine(parent, "repo"));
            repo.AddRepoFile("OpenCodeAvalonia.sln", string.Empty);
            repo.AddRepoFile("tools/OpenCodeAvalonia.SidecarEnsure/Program.cs", "sidecar ensure source");
            repo.AddRepoFile("tools/OpenCodeAvalonia.SidecarEnsure/BunBuildInputNormalizer.cs", "normalizer source");
            repo.AddRepoFile("tools/OpenCodeAvalonia.SidecarEnsure/OpenCodeAvalonia.SidecarEnsure.csproj", "<Project />");
            repo.AddTrackedFile("package.json", "{\"name\":\"root\",\"packageManager\":\"bun@1.3.14\"}");
            repo.AddTrackedFile("bun.lock", CreateBunLock());
            repo.AddTrackedFile("packages/cli/package.json", $"{{\"name\":\"opencode\",\"version\":\"2.5.1\",\"dependencies\":{{\"ghostty-web\":\"{SourceRequest}\"}}}}");
            repo.AddTrackedFile("packages/cli/script/build.ts", "build source", executable: true);
            File.WriteAllText(Path.Combine(repo.UpstreamRoot, UntrackedSentinelName), "must not export", Encoding.UTF8);
            return repo;
        }

        internal IReadOnlyDictionary<string, string> SnapshotSelectedCheckout() =>
            Directory.EnumerateFiles(UpstreamRoot, "*", SearchOption.AllDirectories)
                .OrderBy(static path => path, StringComparer.Ordinal)
                .ToDictionary(
                    path => Path.GetRelativePath(UpstreamRoot, path),
                    path => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path))),
                    StringComparer.Ordinal);

        internal byte[] ReadTrackedObject(string relativePath) => (byte[])trackedFiles[relativePath].Clone();

        internal void WriteArchive(string archivePath, ArchiveVariant variant)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(archivePath)!);
            using var output = File.Create(archivePath);
            if (variant != ArchiveVariant.MissingGlobalHeader)
            {
                WriteGlobalHeader(output, variant);
            }

            if (variant == ArchiveVariant.LocalExtendedHeader)
            {
                WritePaxHeader(output, "pax_local_header", TarEntryType.ExtendedAttributes, new Dictionary<string, string> { ["comment"] = "local" });
            }

            using var writer = new TarWriter(output, TarEntryFormat.Ustar, leaveOpen: false);

            foreach (var (path, sourceBytes) in trackedFiles)
            {
                var bytes = variant == ArchiveVariant.SourceDrift && path == "bun.lock"
                    ? sourceBytes.Concat("\n"u8.ToArray()).ToArray()
                    : sourceBytes;
                WriteRegular(writer, path, bytes, path.EndsWith("build.ts", StringComparison.Ordinal));
            }

            WriteSymlink(writer, "build-link.ts", "packages/cli/script/build.ts");
            switch (variant)
            {
                case ArchiveVariant.Duplicate:
                    WriteRegular(writer, "package.json", trackedFiles["package.json"], executable: false);
                    break;
                case ArchiveVariant.Traversal:
                    WriteRegular(writer, "../escape.txt", "escape"u8.ToArray(), executable: false);
                    break;
                case ArchiveVariant.Absolute:
                    WriteRegular(writer, "/absolute.txt", "escape"u8.ToArray(), executable: false);
                    break;
                case ArchiveVariant.EscapingSymlink:
                    WriteSymlink(writer, "escape-link", "../outside");
                    break;
                case ArchiveVariant.UnsupportedSpecial:
                    writer.WriteEntry(new PaxTarEntry(TarEntryType.Fifo, "unsupported-fifo"));
                    break;
            }
        }

        private static void WriteGlobalHeader(Stream output, ArchiveVariant variant)
        {
            var attributes = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["comment"] = variant == ArchiveVariant.WrongGlobalComment ? new string('0', 40) : ParentGitlink,
            };
            if (variant == ArchiveVariant.UnexpectedGlobalAttribute)
            {
                attributes["unexpected"] = "value";
            }

            WritePaxHeader(output, "pax_global_header", TarEntryType.GlobalExtendedAttributes, attributes);
            if (variant == ArchiveVariant.DuplicateGlobalHeader)
            {
                WritePaxHeader(output, "pax_global_header", TarEntryType.GlobalExtendedAttributes, attributes);
            }
        }

        private static void WritePaxHeader(
            Stream output,
            string name,
            TarEntryType entryType,
            IReadOnlyDictionary<string, string> attributes)
        {
            var data = attributes
                .Select(static pair => CreatePaxRecord(pair.Key, pair.Value))
                .SelectMany(static record => Encoding.UTF8.GetBytes(record))
                .ToArray();
            var header = new byte[512];
            WriteAscii(header, 0, 100, name);
            WriteOctal(header, 100, 8, 0x1A4);
            WriteOctal(header, 108, 8, 0);
            WriteOctal(header, 116, 8, 0);
            WriteOctal(header, 124, 12, data.Length);
            WriteOctal(header, 136, 12, 0);
            Array.Fill(header, (byte)' ', 148, 8);
            header[156] = (byte)entryType;
            WriteAscii(header, 257, 6, "ustar");
            WriteAscii(header, 263, 2, "00");
            WriteOctal(header, 148, 8, header.Sum(static value => value));
            output.Write(header);
            output.Write(data);
            var padding = (512 - (data.Length % 512)) % 512;
            output.Write(new byte[padding]);
        }

        private static string CreatePaxRecord(string key, string value)
        {
            var body = $" {key}={value}\n";
            var length = Encoding.UTF8.GetByteCount(body) + 1;
            while (true)
            {
                var record = length.ToString(System.Globalization.CultureInfo.InvariantCulture) + body;
                var actualLength = Encoding.UTF8.GetByteCount(record);
                if (actualLength == length)
                {
                    return record;
                }

                length = actualLength;
            }
        }

        private static void WriteAscii(byte[] destination, int offset, int length, string value)
        {
            var bytes = Encoding.ASCII.GetBytes(value);
            Array.Copy(bytes, 0, destination, offset, Math.Min(bytes.Length, length));
        }

        private static void WriteOctal(byte[] destination, int offset, int length, int value)
        {
            var text = Convert.ToString(value, 8)!.PadLeft(length - 2, '0');
            WriteAscii(destination, offset, length - 1, text);
            destination[offset + length - 1] = (byte)' ';
        }

        public void Dispose()
        {
        }

        private void AddTrackedFile(string path, string content, bool executable = false)
        {
            var bytes = new UTF8Encoding(false).GetBytes(content);
            trackedFiles.Add(path, bytes);
            var fullPath = Combine(UpstreamRoot, path);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
            File.WriteAllBytes(fullPath, bytes);
            if (executable && !OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(fullPath, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
            }
        }

        private void AddRepoFile(string path, string content)
        {
            var fullPath = Combine(Root, path);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
            File.WriteAllText(fullPath, content, new UTF8Encoding(false));
        }

        private static void WriteRegular(TarWriter writer, string path, byte[] bytes, bool executable)
        {
            using var data = new MemoryStream(bytes);
            TarEntry entry = new UstarTarEntry(TarEntryType.RegularFile, path);
            entry.DataStream = data;
            entry.Mode = executable
                ? UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute
                : UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead;
            writer.WriteEntry(entry);
        }

        private static void WriteSymlink(TarWriter writer, string path, string target) =>
            writer.WriteEntry(new UstarTarEntry(TarEntryType.SymbolicLink, path) { LinkName = target });

        private static string Combine(string root, string path) =>
            path.Split('/').Aggregate(root, static (current, segment) => Path.Combine(current, segment));

        private static string CreateBunLock() => $$"""
            {
              "lockfileVersion": 1,
              "workspaces": {
                "": { "name": "root" },
                "packages/cli": {
                  "name": "opencode",
                  "dependencies": { "ghostty-web": "{{SourceRequest}}" }
                }
              },
              "packages": {
                "opencode/ghostty-web": [
                  "ghostty-web@github:anomalyco/ghostty-web#20bd361",
                  {},
                  "anomalyco-ghostty-web-20bd361",
                  "sha256-AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA="
                ]
              }
            }
            """;
    }

    private sealed class TestEnvironment : IDisposable
    {
        private readonly string? originalPath;

        private TestEnvironment(string? originalPath) => this.originalPath = originalPath;

        internal static TestEnvironment Create(string parent)
        {
            var tools = Path.Combine(parent, "native-tools");
            Directory.CreateDirectory(tools);
            File.WriteAllText(Path.Combine(tools, "git"), string.Empty);
            var bunPath = Path.Combine(tools, OperatingSystem.IsWindows() ? "bun.exe" : "bun");
            File.WriteAllText(bunPath, string.Empty);
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(bunPath, UnixFileMode.UserRead | UnixFileMode.UserExecute);
            }
            var original = Environment.GetEnvironmentVariable("PATH");
            Environment.SetEnvironmentVariable("PATH", tools + Path.PathSeparator + original);
            return new TestEnvironment(original);
        }

        public void Dispose() => Environment.SetEnvironmentVariable("PATH", originalPath);
    }
}
