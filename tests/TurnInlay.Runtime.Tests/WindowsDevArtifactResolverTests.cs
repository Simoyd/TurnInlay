using System.Diagnostics;
using System.Text;
using Xunit;

namespace TurnInlay.Runtime.Tests;

public sealed class WindowsDevArtifactResolverTests
{
    [WindowsPowerShellFact]
    public async Task ProviderLaunchersKeepCliArgumentsSeparateFromNamedDistro()
    {
        var root = CreateTestRoot();
        try
        {
            var repo = CreateFakeRepo(root, "binding fixture");
            var scripts = Directory.CreateDirectory(Path.Combine(repo, "scripts"));
            var source = Directory.GetParent(ResolveResolverPath())!.Parent!.FullName;
            File.WriteAllText(Path.Combine(repo, "turninlay-package.json"), """{"installId":"fixture"}""");
            foreach (var kind in new[] { "dev", "package" })
            {
                // Keep the real CMD and PowerShell binder. Stop before staging or opening any profile.
                var script = $"open-sidecar-{kind}.ps1";
                var text = File.ReadAllText(Path.Combine(source, "scripts", script)).ReplaceLineEndings("\n");
                var end = text.IndexOf("\nClear-OpenCodeEnvironment\n", StringComparison.Ordinal);
                Assert.True(end > 0);
                File.WriteAllText(Path.Combine(kind == "dev" ? scripts.FullName : repo, script),
                    text[..end] + "\n[Console]::WriteLine(\"$Target|$Distro|$($OpenCodeArgs -join '|')\")\n");

                foreach (var target in new[] { "windows", "wsl" })
                {
                    var wrapper = $"sidecar-{kind}-{target}.cmd";
                    var folder = kind == "dev" ? source : Path.Combine(source, "scripts", "package-launchers");
                    var launcher = Path.Combine(repo, wrapper);
                    File.Copy(Path.Combine(folder, wrapper), launcher);
                    var env = new Dictionary<string, string> { ["TEST_LAUNCHER"] = launcher };
                    var result = await RunPowerShellAsync(root, env,
                        "& $env:TEST_LAUNCHER -Cli auth list --format json; exit $LASTEXITCODE");
                    Assert.Equal(0, result.ExitCode);
                    Assert.Equal(target == "windows" ? "Windows||auth|list|--format|json" : "Wsl||auth|list|--format|json", result.StandardOutput);
                    if (target == "wsl")
                    {
                        var named = await RunPowerShellAsync(root, env,
                            "& $env:TEST_LAUNCHER -Distro Ubuntu -Cli api GET /api/info; exit $LASTEXITCODE");
                        Assert.Equal(0, named.ExitCode);
                        Assert.Equal("Wsl|Ubuntu|api|GET|/api/info", named.StandardOutput);
                    }
                    var blank = await RunPowerShellAsync(root, env, "& $env:TEST_LAUNCHER -Distro '   '; exit $LASTEXITCODE");
                    Assert.NotEqual(0, blank.ExitCode);
                }
            }
        }
        finally
        {
            DeleteTestRoot(root);
        }
    }

    [WindowsPowerShellFact]
    public async Task ProviderLaunchersRequestOnlyTheirMissingTargetAndStopOnBuildFailure()
    {
        var root = CreateTestRoot();
        try
        {
            var repo = CreateFakeRepo(root, "source checkout");
            var source = Directory.GetParent(ResolveResolverPath())!.Parent!.FullName;
            Directory.CreateDirectory(Path.Combine(repo, "scripts"));
            foreach (var file in new[] { "sidecar-dev-windows.cmd", "sidecar-dev-wsl.cmd", "run-windows.cmd",
                         "scripts/open-sidecar-dev.ps1", "scripts/resolve-windows-dev-artifact-root.ps1" })
            {
                File.Copy(Path.Combine(source, file), Path.Combine(repo, file));
            }

            // Exercise both real wrappers and the nested build without invoking Bun, WSL or a desktop app.
            var project = Directory.CreateDirectory(Path.Combine(repo, "samples", "TurnInlay.ZellijSampleHost"));
            File.WriteAllText(Path.Combine(project.FullName, "TurnInlay.ZellijSampleHost.csproj"), """
                <Project DefaultTargets="Build">
                  <Target Name="Restore" />
                  <Target Name="Build">
                    <WriteLinesToFile File="$(ArtifactsPath)/requested.txt"
                                      Lines="$(TurnInlayEnsureDevSidecar),$(TurnInlayPackageManagedWslSidecar)" />
                    <Error Text="Intentional staging failure" />
                  </Target>
                </Project>
                """);

            var resolved = await RunResolverAsync(ResolveResolverPath(), repo, root, "run-windows");
            Assert.Equal(0, resolved.ExitCode);
            var profileRoot = Path.Combine(root, "local");
            foreach (var target in new[] { "windows", "wsl" })
            {
                var result = await RunProcessAsync("cmd.exe", ["/d", "/c", Path.Combine(repo, $"sidecar-dev-{target}.cmd")],
                    root, new Dictionary<string, string> { ["LOCALAPPDATA"] = profileRoot });
                Assert.NotEqual(0, result.ExitCode);
                Assert.Contains("Intentional staging failure", result.StandardError);
                Assert.DoesNotContain("Intentional staging failure", result.StandardOutput);
                Assert.False(Directory.Exists(Path.Combine(profileRoot, "TurnInlay", "source-dev")));
            }
            Assert.Equal(["true,false", "false,true"], File.ReadAllLines(Path.Combine(resolved.StandardOutput, "requested.txt")));
        }
        finally
        {
            DeleteTestRoot(root);
        }
    }

    [WindowsPowerShellFact]
    public async Task StagingReachesHelperPublishAndReturnsWithoutLaunchingTheDesktop()
    {
        var root = CreateTestRoot();
        try
        {
            var repo = CreateFakeRepo(root, "source checkout");
            var resolver = ResolveResolverPath();
            var launcher = Path.Combine(repo, "run-windows.cmd");
            Directory.CreateDirectory(Path.Combine(repo, "scripts"));
            File.Copy(resolver, Path.Combine(repo, "scripts", Path.GetFileName(resolver)));
            File.Copy(Path.Combine(Directory.GetParent(resolver)!.Parent!.FullName, "run-windows.cmd"), launcher);

            // Preserve the launcher's exact bytes. Only the two MSBuild projects are fixtures.
            var sample = Directory.CreateDirectory(Path.Combine(repo, "samples", "TurnInlay.ZellijSampleHost"));
            File.WriteAllText(Path.Combine(sample.FullName, "TurnInlay.ZellijSampleHost.csproj"), """
                <Project DefaultTargets="Build">
                  <Target Name="Restore" />
                  <Target Name="Build">
                    <WriteLinesToFile File="$(ArtifactsPath)/bin/TurnInlay.ZellijSampleHost/debug/TurnInlay.ZellijSampleHost.exe"
                                      Lines="inert sample" />
                  </Target>
                </Project>
                """);
            var helper = Directory.CreateDirectory(Path.Combine(repo, "tools", "TurnInlay.SidecarLauncher"));
            File.WriteAllText(Path.Combine(helper.FullName, "TurnInlay.SidecarLauncher.csproj"), """
                <Project>
                  <Target Name="Restore" />
                  <Target Name="Publish">
                    <ItemGroup>
                      <Extension Include="exe;dll;deps.json;runtimeconfig.json" />
                    </ItemGroup>
                    <WriteLinesToFile File="$(PublishDir)/TurnInlay.SidecarLauncher.%(Extension.Identity)" Lines="inert helper" />
                  </Target>
                </Project>
                """);

            var result = await RunPowerShellAsync(root, new Dictionary<string, string>
            {
                ["TURNINLAY_TEST_LAUNCHER"] = launcher,
                ["TURNINLAY_ENABLE_SENSITIVE_BUILD_DIAGNOSTICS"] = "",
            }, "& $env:TURNINLAY_TEST_LAUNCHER --stage-wsl; exit $LASTEXITCODE");
            Assert.Equal(0, result.ExitCode);
            var log = File.ReadAllText(Assert.Single(Directory.EnumerateFiles(root, "launcher.log", SearchOption.AllDirectories)));
            Assert.Contains("PASSED stage=samplehost-build", log);
            Assert.Contains("PASSED stage=launcher-publish", log);
            Assert.DoesNotContain("stage=samplehost-launch", log);
        }
        finally
        {
            DeleteTestRoot(root);
        }
    }

    [WindowsPowerShellFact]
    public async Task ResolverSeparatesCheckoutsAndSupportsPipelineAndCmdCapture()
    {
        var root = CreateTestRoot();
        try
        {
            var artifactBase = Path.Combine(root, "artifact base ! & %");
            var firstRepo = CreateFakeRepo(root, "Repo A ! & %");
            var secondRepo = CreateFakeRepo(root, "Repo B ! & %");
            var resolver = ResolveResolverPath();

            var first = await RunResolverAsync(resolver, firstRepo, artifactBase, "run-windows", ensure: true);
            var second = await RunResolverAsync(resolver, secondRepo, artifactBase, "run-windows", ensure: true);

            Assert.Equal(0, first.ExitCode);
            Assert.Equal(0, second.ExitCode);
            Assert.NotEqual(first.StandardOutput, second.StandardOutput);
            Assert.StartsWith(Path.Combine(artifactBase, "TurnInlay", "dotnet-artifacts"), first.StandardOutput, StringComparison.OrdinalIgnoreCase);
            Assert.EndsWith(Path.Combine("run-windows"), first.StandardOutput, StringComparison.OrdinalIgnoreCase);

            var pipeline = await RunPowerShellAsync(
                artifactBase,
                new Dictionary<string, string>
                {
                    ["TURNINLAY_RESOLVER"] = resolver,
                    ["TURNINLAY_REPO"] = firstRepo,
                },
                "$value = @(& $env:TURNINLAY_RESOLVER -RepoSourceRoot $env:TURNINLAY_REPO -Route run-windows -Ensure); " +
                "if ($value.Count -ne 1 -or [string]::IsNullOrWhiteSpace([string]$value[0])) { exit 91 }; " +
                "[Console]::Out.Write([string]$value[0])");

            Assert.Equal(0, pipeline.ExitCode);
            Assert.Equal(first.StandardOutput, pipeline.StandardOutput);

            var capturePath = Path.Combine(root, "captured root.txt");
            var batchPath = Path.Combine(root, "capture resolver.cmd");
            File.WriteAllText(
                batchPath,
                """
                @echo off
                setlocal EnableExtensions DisableDelayedExpansion
                set "ARTIFACT_ROOT="
                for /f "usebackq delims=" %%I in (`powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%TURNINLAY_RESOLVER%" -RepoSourceRoot "%TURNINLAY_REPO%" -Route run-windows -Ensure`) do if not defined ARTIFACT_ROOT set "ARTIFACT_ROOT=%%I"
                if not defined ARTIFACT_ROOT exit /b 92
                > "%TURNINLAY_CAPTURE%" <nul set /p "=%ARTIFACT_ROOT%"
                exit /b 0
                """,
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

            var cmd = await RunProcessAsync(
                "cmd.exe",
                ["/d", "/c", batchPath],
                artifactBase,
                new Dictionary<string, string>
                {
                    ["TURNINLAY_RESOLVER"] = resolver,
                    ["TURNINLAY_REPO"] = firstRepo,
                    ["TURNINLAY_CAPTURE"] = capturePath,
                });

            Assert.Equal(0, cmd.ExitCode);
            Assert.Equal(first.StandardOutput, File.ReadAllText(capturePath));
        }
        finally
        {
            DeleteTestRoot(root);
        }
    }

    [WindowsPowerShellFact]
    public async Task ResolverCanonicalizesWslAliasesAndPreservesLinuxPathCase()
    {
        var root = CreateTestRoot();
        try
        {
            var resolver = ResolveResolverPath();
            var first = await RunResolverAsync(
                resolver,
                @"\\wsl$\Ubuntu-Test\home\dev\Repo",
                root,
                "run-windows",
                checkoutIdentityOnly: true);
            var alias = await RunResolverAsync(
                resolver,
                @"\\wsl.localhost\ubuntu-test\home\dev\Repo",
                root,
                "run-windows",
                checkoutIdentityOnly: true);
            var caseDistinct = await RunResolverAsync(
                resolver,
                @"\\wsl$\Ubuntu-Test\home\dev\repo",
                root,
                "run-windows",
                checkoutIdentityOnly: true);

            Assert.Equal(0, first.ExitCode);
            Assert.Equal(0, alias.ExitCode);
            Assert.Equal(0, caseDistinct.ExitCode);
            Assert.Equal("wsl:UBUNTU-TEST:/home/dev/Repo", first.StandardOutput);
            Assert.Equal(first.StandardOutput, alias.StandardOutput);
            Assert.NotEqual(first.StandardOutput, caseDistinct.StandardOutput);
        }
        finally
        {
            DeleteTestRoot(root);
        }
    }

    [WindowsPowerShellFact]
    public async Task ResolverPublishesIdentityAtomicallyAndRejectsCorruptOwnership()
    {
        var root = CreateTestRoot();
        try
        {
            var artifactBase = Path.Combine(root, "artifacts");
            var resolver = ResolveResolverPath();
            var repo = CreateFakeRepo(root, "concurrent-repo");

            var firstTask = RunResolverAsync(resolver, repo, artifactBase, "run-windows", ensure: true);
            var secondTask = RunResolverAsync(resolver, repo, artifactBase, "run-windows", ensure: true);
            var results = await Task.WhenAll(firstTask, secondTask);

            Assert.All(results, static result => Assert.Equal(0, result.ExitCode));
            Assert.Equal(results[0].StandardOutput, results[1].StandardOutput);
            var artifactRoot = results[0].StandardOutput;
            var identityStamp = Path.Combine(artifactRoot, ".checkout-root");
            Assert.True(File.Exists(identityStamp));
            Assert.NotEmpty(File.ReadAllText(identityStamp));

            File.WriteAllText(Path.Combine(artifactRoot, ".checkout-root.orphan.tmp"), "incomplete");
            var withOrphan = await RunResolverAsync(resolver, repo, artifactBase, "run-windows", ensure: true);
            Assert.Equal(0, withOrphan.ExitCode);

            File.WriteAllText(identityStamp, string.Empty);
            var corrupt = await RunResolverAsync(resolver, repo, artifactBase, "run-windows", ensure: true);
            Assert.NotEqual(0, corrupt.ExitCode);
            Assert.Contains("identity does not match", corrupt.StandardError, StringComparison.OrdinalIgnoreCase);

            var rootAsFileRepo = CreateFakeRepo(root, "root-as-file");
            var rootAsFilePath = await RunResolverAsync(resolver, rootAsFileRepo, artifactBase, "debug-windows");
            Assert.Equal(0, rootAsFilePath.ExitCode);
            Directory.CreateDirectory(Path.GetDirectoryName(rootAsFilePath.StandardOutput)!);
            File.WriteAllText(rootAsFilePath.StandardOutput, "not a directory");
            var rootAsFile = await RunResolverAsync(resolver, rootAsFileRepo, artifactBase, "debug-windows", ensure: true);
            Assert.NotEqual(0, rootAsFile.ExitCode);
            Assert.Contains("not a directory", rootAsFile.StandardError, StringComparison.OrdinalIgnoreCase);

            var stampAsDirectoryRepo = CreateFakeRepo(root, "stamp-as-directory");
            var stampAsDirectoryPath = await RunResolverAsync(resolver, stampAsDirectoryRepo, artifactBase, "debug-windows");
            Assert.Equal(0, stampAsDirectoryPath.ExitCode);
            Directory.CreateDirectory(Path.Combine(stampAsDirectoryPath.StandardOutput, ".checkout-root"));
            var stampAsDirectory = await RunResolverAsync(resolver, stampAsDirectoryRepo, artifactBase, "debug-windows", ensure: true);
            Assert.NotEqual(0, stampAsDirectory.ExitCode);
            Assert.Contains("identity stamp", stampAsDirectory.StandardError, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            DeleteTestRoot(root);
        }
    }

    private static Task<ProcessResult> RunResolverAsync(
        string resolver,
        string repoRoot,
        string artifactBase,
        string route,
        bool ensure = false,
        bool checkoutIdentityOnly = false)
    {
        var arguments = new List<string>
        {
            "-NoLogo",
            "-NoProfile",
            "-ExecutionPolicy",
            "Bypass",
            "-File",
            resolver,
            "-RepoSourceRoot",
            repoRoot,
            "-Route",
            route,
        };
        if (ensure)
        {
            arguments.Add("-Ensure");
        }

        if (checkoutIdentityOnly)
        {
            arguments.Add("-CheckoutIdentityOnly");
        }

        return RunProcessAsync("powershell.exe", arguments, artifactBase);
    }

    private static Task<ProcessResult> RunPowerShellAsync(
        string artifactBase,
        IReadOnlyDictionary<string, string> environment,
        string command) =>
        RunProcessAsync(
            "powershell.exe",
            ["-NoLogo", "-NoProfile", "-ExecutionPolicy", "Bypass", "-Command", command],
            artifactBase,
            environment);

    private static async Task<ProcessResult> RunProcessAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        string artifactBase,
        IReadOnlyDictionary<string, string>? environment = null)
    {
        var startInfo = new ProcessStartInfo(fileName)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        startInfo.Environment["TEMP"] = artifactBase;
        startInfo.Environment["TMP"] = artifactBase;
        startInfo.Environment["USERPROFILE"] = artifactBase;
        if (environment is not null)
        {
            foreach (var pair in environment)
            {
                startInfo.Environment[pair.Key] = pair.Value;
            }
        }

        var result = await BoundedTestProcess.RunAsync(
            startInfo,
            TimeSpan.FromSeconds(30),
            $"Windows artifact resolver process {Path.GetFileName(fileName)}").ConfigureAwait(false);
        return new ProcessResult(
            result.ExitCode,
            result.StandardOutput.Trim(),
            result.StandardError.Trim());
    }

    private static string CreateTestRoot()
    {
        var root = Path.Combine(Path.GetTempPath(), "TurnInlay", "windows-artifact-resolver-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        return root;
    }

    private static string CreateFakeRepo(string root, string name)
    {
        var repo = Path.Combine(root, name);
        Directory.CreateDirectory(repo);
        File.WriteAllText(Path.Combine(repo, "TurnInlay.sln"), string.Empty);
        return repo;
    }

    private static string ResolveResolverPath()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, "scripts", "resolve-windows-dev-artifact-root.ps1");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Unable to resolve the Windows artifact-root resolver script.");
    }

    private static void DeleteTestRoot(string root)
    {
        try
        {
            Directory.Delete(root, recursive: true);
        }
        catch
        {
        }
    }

    private sealed record ProcessResult(int ExitCode, string StandardOutput, string StandardError);
}

public sealed class WindowsPowerShellFactAttribute : FactAttribute
{
    public WindowsPowerShellFactAttribute()
    {
        if (!OperatingSystem.IsWindows())
        {
            Skip = "Requires Windows PowerShell and cmd.exe semantics.";
        }
    }
}
