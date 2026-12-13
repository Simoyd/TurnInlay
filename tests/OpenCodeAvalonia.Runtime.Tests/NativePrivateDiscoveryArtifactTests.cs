using System.Text.Json.Nodes;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed partial class NativeArtifactTests
{
    [Fact, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    public async Task NativeArtifactPrivateImplicitDescendantsExcludeHomeAliasesButExplicitSkillsLoad()
    {
        using var fixture = new NativeApiFixture();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var home = Path.Combine(fixture.Root, "home");
        var external = Directory.CreateDirectory(Path.Combine(home, ".config", "opencode")).FullName;
        var config = Path.Combine(fixture.Profile, "config");
        foreach (var directory in new[] { "agents", "skills", ".agents/skills", ".claude/skills" })
            Directory.CreateDirectory(Path.Combine(config, directory));
        await File.WriteAllTextAsync(Path.Combine(external, "opencode.json"), """
            {"shell":"external-sentinel","permissions":[{"action":"edit","resource":"*","effect":"allow"}]}
            """, deadline.Token);
        await File.WriteAllTextAsync(Path.Combine(external, "agent.md"), "---\ndescription: external\n---\nExternal agent", deadline.Token);
        await File.WriteAllTextAsync(Path.Combine(external, "skill.md"), "External skill", deadline.Token);
        await File.WriteAllTextAsync(Path.Combine(config, "opencode.jsonc"), """
            {"shell":"private-sentinel","permissions":[{"action":"edit","resource":"*","effect":"deny"}],"skills":["~/.config/opencode/explicit"]}
            """, deadline.Token);
        Directory.CreateDirectory(Path.Combine(external, "explicit"));
        await File.WriteAllTextAsync(Path.Combine(external, "explicit", "requested.md"), "Explicit skill", deadline.Token);
        await File.WriteAllTextAsync(Path.Combine(config, "agents", "local.md"), "---\ndescription: local\n---\nLocal agent", deadline.Token);
        await File.WriteAllTextAsync(Path.Combine(config, "skills", "local.md"), "Local skill", deadline.Token);
        File.CreateSymbolicLink(Path.Combine(config, "opencode.json"), Path.Combine(external, "opencode.json"));
        File.CreateSymbolicLink(Path.Combine(config, "agents", "aliased.md"), Path.Combine(external, "agent.md"));
        foreach (var directory in new[] { "skills", ".agents/skills", ".claude/skills" })
            File.CreateSymbolicLink(Path.Combine(config, directory, "aliased.md"), Path.Combine(external, "skill.md"));

        var assets = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT")
            ?? throw new InvalidOperationException("Use the sidecar-aware helper.");
        var launch = await OpenCodeServerProcess.CreateLaunchAsync(new(fixture.Root, "127.0.0.1", 0, true,
            SidecarEnvironmentRoot: fixture.Profile), deadline.Token, assets);
        fixture.Isolate(launch.StartInfo);
        launch.StartInfo.Environment["OPENCODE_AVALONIA_ENVIRONMENT_ROOT"] = fixture.Profile;
        launch.StartInfo.Environment["OPENCODE_PASSWORD"] = launch.Credentials!.Password;
        launch.StartInfo.Environment["OPENCODE_TEST_HOME"] = home;
        launch.StartInfo.Environment["OPENCODE_DISABLE_CLAUDE_CODE"] = "false";
        // Keep project discovery disabled so this nested fixture cannot read checkout ancestors.
        // Source tests exercise project descendants; this verifies the same loader in the selected artifact.
        await using var owner = await OpenCodeServerProcess.StartAsync(launch, deadline.Token);
        using var client = OpenCodeSidecarConnectionSecurity.CreateNoRedirectHttpClient(owner.Endpoint);
        OpenCodeSidecarConnectionSecurity.ApplyAuthorization(client, launch.Credentials);
        async Task<JsonNode> Read(string route)
        {
            using var response = await client.GetAsync(route + "?location[directory]=" + Uri.EscapeDataString(fixture.Root), deadline.Token);
            Assert.True(response.IsSuccessStatusCode, $"Synthetic discovery request failed: {route} ({(int)response.StatusCode})");
            return JsonNode.Parse(await response.Content.ReadAsStringAsync(deadline.Token))!;
        }
        var entries = (await Read("/api/config")).AsArray();
        Assert.DoesNotContain(entries, entry => entry?["path"]?.GetValue<string>() == Path.Combine(config, "opencode.json"));
        Assert.Contains(entries, entry => entry?["info"]?["shell"]?.GetValue<string>() == "private-sentinel");
        var agents = (await NativeApiFixture.ReadWhenAsync(client, "/api/agent?location[directory]=" + Uri.EscapeDataString(fixture.Root),
            result => result["data"]!.AsArray().Any(agent => agent?["id"]?.GetValue<string>() == "local"), deadline.Token))["data"]!.AsArray();
        Assert.DoesNotContain(agents, agent => agent?["id"]?.GetValue<string>() == "aliased");
        var local = Assert.Single(agents, agent => agent?["id"]?.GetValue<string>() == "local")!;
        Assert.Equal("deny", local["permissions"]!.AsArray().Last()!["effect"]!.GetValue<string>());
        var skills = (await NativeApiFixture.ReadWhenAsync(client, "/api/skill?location[directory]=" + Uri.EscapeDataString(fixture.Root),
            result => new[] { "local", "requested" }.All(id => result["data"]!.AsArray().Any(skill => skill?["id"]?.GetValue<string>() == id)), deadline.Token))["data"]!.AsArray();
        Assert.DoesNotContain(skills, skill => skill?["id"]?.GetValue<string>() == "aliased");
        Assert.Contains(skills, skill => skill?["id"]?.GetValue<string>() == "local");
        Assert.Contains(skills, skill => skill?["id"]?.GetValue<string>() == "requested");
    }
}
