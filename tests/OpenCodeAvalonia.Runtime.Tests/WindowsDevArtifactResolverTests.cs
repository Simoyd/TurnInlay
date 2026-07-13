using System.Diagnostics;
using System.Text;
using Xunit;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class WindowsDevArtifactResolverTests
{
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
            Assert.StartsWith(Path.Combine(artifactBase, "OpenCodeAvalonia", "dotnet-artifacts"), first.StandardOutput, StringComparison.OrdinalIgnoreCase);
            Assert.EndsWith(Path.Combine("run-windows"), first.StandardOutput, StringComparison.OrdinalIgnoreCase);

            var pipeline = await RunPowerShellAsync(
                artifactBase,
                new Dictionary<string, string>
                {
                    ["OCA_RESOLVER"] = resolver,
                    ["OCA_REPO"] = firstRepo,
                },
                "$value = @(& $env:OCA_RESOLVER -RepoSourceRoot $env:OCA_REPO -Route run-windows -Ensure); " +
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
                for /f "usebackq delims=" %%I in (`powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%OCA_RESOLVER%" -RepoSourceRoot "%OCA_REPO%" -Route run-windows -Ensure`) do if not defined ARTIFACT_ROOT set "ARTIFACT_ROOT=%%I"
                if not defined ARTIFACT_ROOT exit /b 92
                > "%OCA_CAPTURE%" <nul set /p "=%ARTIFACT_ROOT%"
                exit /b 0
                """,
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

            var cmd = await RunProcessAsync(
                "cmd.exe",
                ["/d", "/c", batchPath],
                artifactBase,
                new Dictionary<string, string>
                {
                    ["OCA_RESOLVER"] = resolver,
                    ["OCA_REPO"] = firstRepo,
                    ["OCA_CAPTURE"] = capturePath,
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

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException($"Unable to start {fileName}.");
        var standardOutput = process.StandardOutput.ReadToEndAsync();
        var standardError = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync().ConfigureAwait(false);
        return new ProcessResult(
            process.ExitCode,
            (await standardOutput.ConfigureAwait(false)).Trim(),
            (await standardError.ConfigureAwait(false)).Trim());
    }

    private static string CreateTestRoot()
    {
        var root = Path.Combine(Path.GetTempPath(), "OpenCodeAvalonia", "windows-artifact-resolver-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        return root;
    }

    private static string CreateFakeRepo(string root, string name)
    {
        var repo = Path.Combine(root, name);
        Directory.CreateDirectory(repo);
        File.WriteAllText(Path.Combine(repo, "OpenCodeAvalonia.sln"), string.Empty);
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
