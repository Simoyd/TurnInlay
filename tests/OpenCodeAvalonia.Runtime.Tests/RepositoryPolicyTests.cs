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
