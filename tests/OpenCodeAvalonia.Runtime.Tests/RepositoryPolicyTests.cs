using System.Text.Json;
using System.Text.RegularExpressions;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class RepositoryPolicyTests
{
    private static readonly string[] ProhibitedAvaloniaDeveloperToolsTerms =
    [
        "AvaloniaUI.DiagnosticsSupport",
        "AvaloniaUI.DeveloperTools",
        "Avalonia.Diagnostics",
        "WithDeveloperTools",
        "AttachDeveloperTools",
        "AttachDevTools",
    ];

    [Fact]
    public void RepositorySourcesDoNotIntegrateAvaloniaDeveloperTools()
    {
        var repoRoot = ResolveRepoRoot();
        var sourceFiles = new[] { "src", "samples", "tests", "tools" }
            .SelectMany(directory => Directory.EnumerateFiles(
                Path.Combine(repoRoot, directory),
                "*",
                SearchOption.AllDirectories))
            .Concat(Directory.EnumerateFiles(repoRoot, "*", SearchOption.TopDirectoryOnly))
            .Where(static path => Path.GetExtension(path) is ".cs" or ".csproj" or ".props" or ".targets" or ".axaml")
            .Where(static path => !path.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .Where(static path => !path.EndsWith("RepositoryPolicyTests.cs", StringComparison.Ordinal));

        foreach (var path in sourceFiles)
        {
            var source = File.ReadAllText(path);
            Assert.DoesNotContain(
                ProhibitedAvaloniaDeveloperToolsTerms,
                term => source.Contains(term, StringComparison.Ordinal));
        }
    }

    [Fact]
    public void ProjectAgentConfigurationFailsClosedForRemoteCapableTools()
    {
        var repoRoot = ResolveRepoRoot();
        using var config = JsonDocument.Parse(File.ReadAllText(Path.Combine(repoRoot, "opencode.json")));
        var permission = config.RootElement.GetProperty("permission");

        Assert.Equal("deny", permission.GetProperty("webfetch").GetString());
        Assert.Equal("deny", permission.GetProperty("websearch").GetString());
        var bash = permission.GetProperty("bash");
        Assert.Equal("deny", bash.GetProperty("*").GetString());
        Assert.Equal("allow", bash.GetProperty("bash scripts/agent-local-exec.sh *").GetString());
    }

    [Fact]
    public void AgentWorkflowHasNoRemoteTransportImplementation()
    {
        var repoRoot = ResolveRepoRoot();
        var scripts = Directory.EnumerateFiles(Path.Combine(repoRoot, "scripts"), "agent-*", SearchOption.TopDirectoryOnly)
            .Select(File.ReadAllText)
            .ToArray();

        Assert.DoesNotContain(scripts, source => source.Contains("origin/dev", StringComparison.Ordinal));
        var transportInvocation = new Regex(
            "^\\s*git(?:\\s+-C\\s+\\\"[^\\\"]+\\\")?\\s+(?:fetch|push|pull|clone|ls-remote)\\b",
            RegexOptions.Multiline | RegexOptions.CultureInvariant);
        Assert.DoesNotContain(scripts, source => transportInvocation.IsMatch(source));

        Assert.False(File.Exists(Path.Combine(repoRoot, "scripts", "agent-merge-to-dev.ps1")));
        Assert.False(File.Exists(Path.Combine(repoRoot, "scripts", "agent-merge-to-dev-fastpath.ps1")));
        Assert.False(File.Exists(Path.Combine(repoRoot, "scripts", "agent-recover-merge-closeout.ps1")));
    }

    [Fact]
    public void SidecarEnsureUsesOnlyLocalSourceAndOfflineDependencyInstallation()
    {
        var repoRoot = ResolveRepoRoot();
        var source = File.ReadAllText(Path.Combine(repoRoot, "tools", "OpenCodeAvalonia.SidecarEnsure", "Program.cs"));

        Assert.DoesNotContain("[\"submodule\", \"update\", \"--init\"", source, StringComparison.Ordinal);
        Assert.Contains("\"install\", \"--offline\", \"--frozen-lockfile\", \"--ignore-scripts\"", source, StringComparison.Ordinal);
    }

    private static string ResolveRepoRoot()
    {
        for (var current = new DirectoryInfo(AppContext.BaseDirectory); current is not null; current = current.Parent)
        {
            if (File.Exists(Path.Combine(current.FullName, "OpenCodeAvalonia.sln")))
            {
                return current.FullName;
            }
        }

        throw new InvalidOperationException("Unable to resolve the OpenCodeAvalonia repository root.");
    }
}
