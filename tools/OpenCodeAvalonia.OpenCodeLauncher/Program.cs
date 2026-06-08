using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.OpenCodeLauncher;

internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        try
        {
            if (args.Length == 0 || IsHelp(args[0]))
            {
                PrintUsage();
                return args.Length == 0 ? 2 : 0;
            }

            return args[0] switch
            {
                "resolve-current" => await ResolveCurrentAsync(args[1..]).ConfigureAwait(false),
                "resolve-managed-wsl" => await ResolveManagedWslAsync(args[1..]).ConfigureAwait(false),
                _ => FailUsage($"Unknown command '{args[0]}'."),
            };
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Console.Error.WriteLine($"[OpenCode launcher] {exception.Message}");
            return 1;
        }
    }

    private static async Task<int> ResolveCurrentAsync(IReadOnlyList<string> args)
    {
        var root = ReadRequiredOption(args, "--root");
        var resolved = await OpenCodeRuntimeSidecarResolver.ResolveFromRootAsync(
            root,
            Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT"),
            CancellationToken.None).ConfigureAwait(false);
        WriteKeyValue("executablePath", resolved.ExecutablePath);
        WriteKeyValue("version", resolved.Version);
        WriteKeyValue("runtimeIdentifier", resolved.Asset.RuntimeIdentifier);
        return 0;
    }

    private static async Task<int> ResolveManagedWslAsync(IReadOnlyList<string> args)
    {
        var packageRoot = ReadRequiredOption(args, "--package-root");
        var stateLabel = ReadRequiredOption(args, "--state-label");
        var distro = ReadOptionalOption(args, "--distro");

        // Interactive launchers must use the package/dev-staged archive selected by the caller.
        // Do not let development override variables redirect to an arbitrary preinstalled Linux sidecar.
        Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_WSL_LINUX_SIDECAR_PATH", null);
        Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_WSL_PACKAGE_ASSET_ROOT", null);

        var resolved = await OpenCodeRuntimeSidecarResolver.ResolveManagedWslAsync(
            distro,
            packageRoot,
            OpenCodeManagedWslProcessCommandRunner.Shared,
            requireWindowsHost: true,
            stateScope: new OpenCodeManagedWslStateScope(stateLabel),
            CancellationToken.None).ConfigureAwait(false);
        WriteKeyValue("distro", resolved.Distro);
        WriteKeyValue("linuxExecutablePath", resolved.LinuxExecutablePath);
        WriteKeyValue("version", resolved.Version);
        WriteKeyValue("runtimeIdentifier", resolved.Asset.RuntimeIdentifier);
        return 0;
    }

    private static string ReadRequiredOption(IReadOnlyList<string> args, string name)
    {
        var value = ReadOptionalOption(args, name);
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException($"Missing required option {name}.");
        }

        return value;
    }

    private static string? ReadOptionalOption(IReadOnlyList<string> args, string name)
    {
        for (var index = 0; index < args.Count; index++)
        {
            if (!string.Equals(args[index], name, StringComparison.Ordinal))
            {
                continue;
            }

            if (index + 1 >= args.Count || args[index + 1].StartsWith("--", StringComparison.Ordinal))
            {
                throw new ArgumentException($"{name} requires a value.");
            }

            return args[index + 1];
        }

        return null;
    }

    private static int FailUsage(string message)
    {
        Console.Error.WriteLine($"[OpenCode launcher] {message}");
        PrintUsage();
        return 2;
    }

    private static bool IsHelp(string value)
    {
        return string.Equals(value, "-h", StringComparison.Ordinal)
            || string.Equals(value, "--help", StringComparison.Ordinal)
            || string.Equals(value, "/?", StringComparison.Ordinal);
    }

    private static void PrintUsage()
    {
        Console.Error.WriteLine("Usage:");
        Console.Error.WriteLine("  OpenCodeAvalonia.OpenCodeLauncher resolve-current --root <app-or-artifact-root>");
        Console.Error.WriteLine("  OpenCodeAvalonia.OpenCodeLauncher resolve-managed-wsl --package-root <app-or-artifact-root> --state-label <profile-label> [--distro <Ubuntu|Ubuntu-*>]");
    }

    private static void WriteKeyValue(string key, string value)
    {
        if (value.IndexOfAny(['\r', '\n']) >= 0)
        {
            throw new InvalidOperationException($"Resolved {key} contained a newline and cannot be returned to scripts safely.");
        }

        Console.WriteLine($"{key}={value}");
    }
}
