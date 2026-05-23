using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace OpenCodeAvalonia.LspBroker;

internal static class Program
{
    private static readonly JsonSerializerOptions JsonOptions = BrokerJson.Options;

    public static async Task<int> Main(string[] args)
    {
        try
        {
            var command = CommandLineParser.Parse(args);
            if (command.ShowHelp)
            {
                PrintUsage();
                return 0;
            }

            if (command.Kind == BrokerCommandKind.Worker)
            {
                await BrokerWorker.RunAsync(command, CancellationToken.None).ConfigureAwait(false);
                return 0;
            }

            var result = await BrokerFrontend.RunAsync(command, CancellationToken.None).ConfigureAwait(false);
            Console.WriteLine(result.ToJsonString(JsonOptions));
            return result["ok"]?.GetValue<bool>() == true ? 0 : 1;
        }
        catch (CommandLineException exception)
        {
            Console.Error.WriteLine(exception.Message);
            PrintUsage();
            return 2;
        }
        catch (ToolFailureException exception)
        {
            Console.WriteLine(BrokerJson.Error(exception.Code, exception.Message, exception.Blocker).ToJsonString(JsonOptions));
            return 1;
        }
        catch (Exception exception)
        {
            Console.WriteLine(BrokerJson.Error("unexpectedFailure", exception.Message, null).ToJsonString(JsonOptions));
            return 1;
        }
    }

    private static void PrintUsage()
    {
        Console.Error.WriteLine("Usage: dotnet run --project tools/OpenCodeAvalonia.LspBroker -- <ensure|status|stop|document-symbols|hover|definition|references|diagnostics> --root <task-worktree> [--solution OpenCodeAvalonia.sln] [file.cs] [line character]");
    }
}

internal enum BrokerCommandKind
{
    Ensure,
    Status,
    Stop,
    DocumentSymbols,
    Hover,
    Definition,
    References,
    Diagnostics,
    Worker,
}

internal sealed record BrokerCommand(
    BrokerCommandKind Kind,
    string Root,
    string Solution,
    string? File,
    int? Line,
    int? Character,
    string? StateDirectory,
    string? WorkerKey,
    string? ServerPath,
    string? ServerVersion,
    string? DotnetVersion,
    bool ShowHelp);

internal static class CommandLineParser
{
    public static BrokerCommand Parse(IReadOnlyList<string> args)
    {
        if (args.Count == 0 || args.Contains("--help", StringComparer.OrdinalIgnoreCase) || args.Contains("-h", StringComparer.OrdinalIgnoreCase))
        {
            return new BrokerCommand(BrokerCommandKind.Status, string.Empty, "OpenCodeAvalonia.sln", null, null, null, null, null, null, null, null, ShowHelp: true);
        }

        if (string.Equals(args[0], "--worker", StringComparison.OrdinalIgnoreCase))
        {
            var workerOptions = ParseOptions(args.Skip(1).ToArray(), out var workerRest);
            if (workerRest.Count != 0)
            {
                throw new CommandLineException("Worker mode does not accept positional arguments.");
            }

            return new BrokerCommand(
                BrokerCommandKind.Worker,
                Required(workerOptions, "root"),
                Required(workerOptions, "solution"),
                null,
                null,
                null,
                Required(workerOptions, "state-dir"),
                Required(workerOptions, "worker-key"),
                Required(workerOptions, "server-path"),
                Required(workerOptions, "server-version"),
                Required(workerOptions, "dotnet-version"),
                ShowHelp: false);
        }

        var kind = ParseKind(args[0]);
        var options = ParseOptions(args.Skip(1).ToArray(), out var rest);
        var root = Required(options, "root");
        var solution = options.TryGetValue("solution", out var explicitSolution) ? explicitSolution : "OpenCodeAvalonia.sln";

        return kind switch
        {
            BrokerCommandKind.Ensure or BrokerCommandKind.Status or BrokerCommandKind.Stop when rest.Count == 0 => new BrokerCommand(kind, root, solution, null, null, null, null, null, null, null, null, false),
            BrokerCommandKind.DocumentSymbols or BrokerCommandKind.Diagnostics when rest.Count == 1 => new BrokerCommand(kind, root, solution, rest[0], null, null, null, null, null, null, null, false),
            BrokerCommandKind.Hover or BrokerCommandKind.Definition or BrokerCommandKind.References when rest.Count == 3 => new BrokerCommand(kind, root, solution, rest[0], ParsePositiveInt(rest[1], "line"), ParsePositiveInt(rest[2], "character"), null, null, null, null, null, false),
            _ => throw new CommandLineException($"Invalid arguments for command '{args[0]}'."),
        };
    }

    private static BrokerCommandKind ParseKind(string value)
    {
        return value.ToLowerInvariant() switch
        {
            "ensure" => BrokerCommandKind.Ensure,
            "status" => BrokerCommandKind.Status,
            "stop" => BrokerCommandKind.Stop,
            "document-symbols" => BrokerCommandKind.DocumentSymbols,
            "hover" => BrokerCommandKind.Hover,
            "definition" => BrokerCommandKind.Definition,
            "references" => BrokerCommandKind.References,
            "diagnostics" => BrokerCommandKind.Diagnostics,
            _ => throw new CommandLineException($"Unknown command '{value}'."),
        };
    }

    private static Dictionary<string, string> ParseOptions(IReadOnlyList<string> args, out List<string> rest)
    {
        var options = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        rest = [];

        for (var i = 0; i < args.Count; i++)
        {
            var value = args[i];
            if (!value.StartsWith("--", StringComparison.Ordinal))
            {
                rest.Add(value);
                continue;
            }

            var option = value[2..];
            if (option.Length == 0)
            {
                throw new CommandLineException("Empty option name.");
            }

            if (i + 1 >= args.Count || args[i + 1].StartsWith("--", StringComparison.Ordinal))
            {
                throw new CommandLineException($"Missing value for --{option}.");
            }

            options[option] = args[++i];
        }

        return options;
    }

    private static string Required(IReadOnlyDictionary<string, string> options, string name)
    {
        return options.TryGetValue(name, out var value) && !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new CommandLineException($"Missing required --{name} option.");
    }

    private static int ParsePositiveInt(string value, string name)
    {
        if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) || parsed < 1)
        {
            throw new CommandLineException($"{name} must be a 1-based positive integer.");
        }

        return parsed;
    }
}

internal static class BrokerFrontend
{
    private static readonly TimeSpan EnsureTimeout = TimeSpan.FromSeconds(30);

    public static async Task<JsonObject> RunAsync(BrokerCommand command, CancellationToken cancellationToken)
    {
        var root = PathGuard.CanonicalizeRoot(command.Root);
        var solution = PathGuard.CanonicalizeSolution(root, command.Solution);

        return command.Kind switch
        {
            BrokerCommandKind.Ensure => await EnsureAsync(root, solution, cancellationToken).ConfigureAwait(false),
            BrokerCommandKind.Status => await SendExistingWorkerCommandAsync(command, root, solution, null, cancellationToken).ConfigureAwait(false),
            BrokerCommandKind.Stop => await SendExistingWorkerCommandAsync(command, root, solution, null, cancellationToken).ConfigureAwait(false),
            BrokerCommandKind.DocumentSymbols or BrokerCommandKind.Diagnostics or BrokerCommandKind.Hover or BrokerCommandKind.Definition or BrokerCommandKind.References => await SendExistingWorkerCommandAsync(command, root, solution, CreateQueryPayload(command, root), cancellationToken).ConfigureAwait(false),
            _ => throw new ToolFailureException("invalidCommand", $"Unsupported command '{command.Kind}'."),
        };
    }

    private static async Task<JsonObject> EnsureAsync(string root, string solution, CancellationToken cancellationToken)
    {
        var serverPath = CommandProbe.ResolveCommandPath("csharp-ls");
        var serverVersion = await CommandProbe.InvokeTextAsync(serverPath, ["--version"], root, "csharpLsUnavailable", "Unable to run csharp-ls --version.", cancellationToken).ConfigureAwait(false);
        var dotnetVersion = await CommandProbe.VerifyDotnet10Async(root, cancellationToken).ConfigureAwait(false);
        var identity = WorkerIdentity.Create(root, solution, serverPath, serverVersion, dotnetVersion);
        var stateDirectory = StatePaths.GetWorkerDirectory(root, identity.WorkerKey);
        StatePaths.EnsurePrivateDirectory(stateDirectory);
        var token = TokenStore.CreateOrRead(StatePaths.GetTokenPath(stateDirectory));

        var existing = WorkerState.TryRead(StatePaths.GetStatePath(stateDirectory));
        if (existing is not null && WorkerIdentity.Matches(existing.Identity, identity))
        {
            var existingStatus = await WorkerClient.TryPostAsync(existing, token, "status", null, cancellationToken).ConfigureAwait(false);
            if (existingStatus is not null && existingStatus["ok"]?.GetValue<bool>() == true)
            {
                return existingStatus;
            }

            if (ProcessUtilities.IsProcessRunning(existing.Pid))
            {
                throw new ToolFailureException("staleWorkerUnreachable", "A matching LSP broker worker process is still running but did not answer loopback IPC. Stop it manually or remove the stale worker after inspection.", "stale-worker-unreachable");
            }
        }

        StartWorker(root, solution, stateDirectory, identity);

        var deadline = Stopwatch.StartNew();
        while (deadline.Elapsed < EnsureTimeout)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await Task.Delay(250, cancellationToken).ConfigureAwait(false);
            var state = WorkerState.TryRead(StatePaths.GetStatePath(stateDirectory));
            if (state is null)
            {
                continue;
            }

            var status = await WorkerClient.TryPostAsync(state, token, "status", null, cancellationToken).ConfigureAwait(false);
            if (status is not null && status["ok"]?.GetValue<bool>() == true && status["ready"]?.GetValue<bool>() == true)
            {
                return status;
            }

            if (!ProcessUtilities.IsProcessRunning(state.Pid))
            {
                throw new ToolFailureException("workerExited", "The LSP broker worker exited before reporting readiness.", "worker-exited-before-ready");
            }
        }

        throw new ToolFailureException("ensureTimeout", "Timed out waiting for the LSP broker worker to initialize csharp-ls.", "lsp-worker-readiness-timeout");
    }

    private static void StartWorker(string root, string solution, string stateDirectory, WorkerIdentity identity)
    {
        var currentProcess = Environment.ProcessPath ?? throw new ToolFailureException("processPathUnavailable", "Unable to resolve the current broker executable path.");
        var fileName = currentProcess.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ? "dotnet" : currentProcess;
        var args = new List<string>();
        if (currentProcess.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
        {
            args.Add(currentProcess);
        }

        args.AddRange([
            "--worker",
            "--root", root,
            "--solution", solution,
            "--state-dir", stateDirectory,
            "--worker-key", identity.WorkerKey,
            "--server-path", identity.ServerPath,
            "--server-version", identity.ServerVersion,
            "--dotnet-version", identity.DotnetVersion,
        ]);

        var startInfo = new ProcessStartInfo(fileName)
        {
            WorkingDirectory = root,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };

        foreach (var arg in args)
        {
            startInfo.ArgumentList.Add(arg);
        }

        try
        {
            Process.Start(startInfo)?.Dispose();
        }
        catch (Exception exception)
        {
            throw new ToolFailureException("workerStartFailed", $"Unable to start the LSP broker worker: {exception.Message}", "worker-process-start-failed");
        }
    }

    private static async Task<JsonObject> SendExistingWorkerCommandAsync(BrokerCommand command, string root, string solution, JsonObject? payload, CancellationToken cancellationToken)
    {
        var state = WorkerState.Find(root, solution);
        if (state is null)
        {
            throw new ToolFailureException("workerNotFound", "No matching LSP broker worker is running for the requested root and solution. Run ensure first from write mode.", "worker-not-found");
        }

        var token = TokenStore.Read(StatePaths.GetTokenPath(state.StateDirectory));
        try
        {
            return await WorkerClient.PostAsync(state, token, CommandToPath(command.Kind), payload, cancellationToken).ConfigureAwait(false);
        }
        catch (ToolFailureException)
        {
            throw;
        }
        catch (Exception exception)
        {
            var code = ProcessUtilities.IsProcessRunning(state.Pid) ? "workerUnreachable" : "workerNotRunning";
            throw new ToolFailureException(code, $"Matching LSP broker worker state exists, but the worker did not answer: {exception.Message}", code);
        }
    }

    private static JsonObject CreateQueryPayload(BrokerCommand command, string root)
    {
        var file = PathGuard.CanonicalizeTargetFile(root, command.File ?? throw new CommandLineException("Missing target file."));
        var payload = new JsonObject
        {
            ["file"] = file,
        };
        if (command.Line is not null && command.Character is not null)
        {
            payload["line"] = command.Line.Value;
            payload["character"] = command.Character.Value;
        }

        return payload;
    }

    private static string CommandToPath(BrokerCommandKind kind)
    {
        return kind switch
        {
            BrokerCommandKind.Status => "status",
            BrokerCommandKind.Stop => "stop",
            BrokerCommandKind.DocumentSymbols => "document-symbols",
            BrokerCommandKind.Hover => "hover",
            BrokerCommandKind.Definition => "definition",
            BrokerCommandKind.References => "references",
            BrokerCommandKind.Diagnostics => "diagnostics",
            _ => throw new ToolFailureException("invalidCommand", $"Command '{kind}' cannot be sent to a worker."),
        };
    }
}

internal static class BrokerWorker
{
    public static async Task RunAsync(BrokerCommand command, CancellationToken cancellationToken)
    {
        var root = PathGuard.CanonicalizeRoot(command.Root);
        var solution = PathGuard.CanonicalizeSolution(root, command.Solution);
        var identity = WorkerIdentity.Create(root, solution, command.ServerPath ?? throw new ToolFailureException("missingServerPath", "Worker mode requires a server path."), command.ServerVersion ?? string.Empty, command.DotnetVersion ?? string.Empty);
        if (!string.Equals(identity.WorkerKey, command.WorkerKey, StringComparison.Ordinal))
        {
            throw new ToolFailureException("workerIdentityMismatch", "Worker key does not match the requested root, solution, and server identity.");
        }

        var stateDirectory = StatePaths.CanonicalizeDirectory(command.StateDirectory ?? throw new ToolFailureException("missingStateDirectory", "Worker mode requires a state directory."), root);
        var expectedStateDirectory = StatePaths.CanonicalizeDirectory(StatePaths.GetWorkerDirectory(root, identity.WorkerKey), root);
        if (!string.Equals(stateDirectory, expectedStateDirectory, PathGuard.PathComparison))
        {
            throw new ToolFailureException("workerStateDirectoryMismatch", "Worker state directory must match the expected artifacts/oca-lsp worker directory for this root and identity.", "worker-state-directory-mismatch");
        }

        StatePaths.EnsurePrivateDirectory(stateDirectory);
        var token = TokenStore.Read(StatePaths.GetTokenPath(stateDirectory));
        await using var log = new WorkerLog(StatePaths.GetLogPath(stateDirectory));
        using var lsp = new CSharpLspClient(root, solution, identity, log);
        using var server = new WorkerHttpServer(IPAddress.Loopback, token, log);

        var state = new WorkerState(
            SchemaVersion: 1,
            WorkerKey: identity.WorkerKey,
            Pid: Environment.ProcessId,
            Port: server.Port,
            Ready: false,
            Root: root,
            Solution: solution,
            StateDirectory: stateDirectory,
            StartedAtUtc: DateTimeOffset.UtcNow,
            Identity: identity,
            Capabilities: null);
        state.Write(StatePaths.GetStatePath(stateDirectory));

        await lsp.StartAsync(cancellationToken).ConfigureAwait(false);
        var readyProbe = await lsp.ReadinessProbeAsync(cancellationToken).ConfigureAwait(false);
        state = state with { Ready = true, Capabilities = readyProbe };
        state.Write(StatePaths.GetStatePath(stateDirectory));

        server.Map("status", _ => Task.FromResult(WorkerResponses.Status(state)));
        server.Map("document-symbols", payload => lsp.DocumentSymbolsAsync(RequiredFile(payload), cancellationToken));
        server.Map("hover", payload => lsp.HoverAsync(RequiredFile(payload), RequiredPosition(payload), cancellationToken));
        server.Map("definition", payload => lsp.DefinitionAsync(RequiredFile(payload), RequiredPosition(payload), cancellationToken));
        server.Map("references", payload => lsp.ReferencesAsync(RequiredFile(payload), RequiredPosition(payload), cancellationToken));
        server.Map("diagnostics", payload => lsp.DiagnosticsAsync(RequiredFile(payload), cancellationToken));
        server.Map("stop", async payload =>
        {
            await lsp.StopAsync(CancellationToken.None).ConfigureAwait(false);
            _ = Task.Run(async () =>
            {
                await Task.Delay(100).ConfigureAwait(false);
                Environment.Exit(0);
            });
            return WorkerResponses.Stopped(state);
        });

        await server.RunAsync(cancellationToken).ConfigureAwait(false);
    }

    private static string RequiredFile(JsonObject? payload)
    {
        return payload?["file"]?.GetValue<string>() ?? throw new ToolFailureException("missingFile", "Worker request missing file.");
    }

    private static LspPosition RequiredPosition(JsonObject? payload)
    {
        var line = payload?["line"]?.GetValue<int>() ?? throw new ToolFailureException("missingLine", "Worker request missing line.");
        var character = payload?["character"]?.GetValue<int>() ?? throw new ToolFailureException("missingCharacter", "Worker request missing character.");
        if (line < 1 || character < 1)
        {
            throw new ToolFailureException("invalidPosition", "Line and character are 1-based and must be positive.");
        }

        return new LspPosition(line - 1, character - 1);
    }
}

internal sealed record LspPosition(int Line, int Character);

internal sealed record WorkerIdentity(
    string WorkerKey,
    string Root,
    string Solution,
    string ServerCommand,
    string ServerPath,
    string ServerVersion,
    string DotnetVersion,
    string[] ServerArguments)
{
    public static WorkerIdentity Create(string root, string solution, string serverPath, string serverVersion, string dotnetVersion)
    {
        var args = new[] { "--solution", Path.GetRelativePath(root, solution), "--loglevel", "warning" };
        var material = string.Join('\n', [root, solution, "csharp-ls", serverPath, serverVersion.Trim(), dotnetVersion.Trim(), .. args]);
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(material)))[..32].ToLowerInvariant();
        return new WorkerIdentity(key, root, solution, "csharp-ls", serverPath, serverVersion.Trim(), dotnetVersion.Trim(), args);
    }

    public static bool Matches(WorkerIdentity left, WorkerIdentity right)
    {
        return string.Equals(left.WorkerKey, right.WorkerKey, StringComparison.Ordinal)
            && string.Equals(left.Root, right.Root, PathGuard.PathComparison)
            && string.Equals(left.Solution, right.Solution, PathGuard.PathComparison)
            && string.Equals(left.ServerPath, right.ServerPath, PathGuard.PathComparison)
            && string.Equals(left.ServerVersion, right.ServerVersion, StringComparison.Ordinal)
            && string.Equals(left.DotnetVersion, right.DotnetVersion, StringComparison.Ordinal);
    }
}

internal sealed record WorkerState(
    int SchemaVersion,
    string WorkerKey,
    int Pid,
    int Port,
    bool Ready,
    string Root,
    string Solution,
    string StateDirectory,
    DateTimeOffset StartedAtUtc,
    WorkerIdentity Identity,
    JsonObject? Capabilities)
{
    public void Write(string path)
    {
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(this, BrokerJson.Options), Encoding.UTF8);
        File.Move(temporary, path, overwrite: true);
    }

    public static WorkerState? TryRead(string path)
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<WorkerState>(File.ReadAllText(path, Encoding.UTF8), BrokerJson.Options) : null;
        }
        catch
        {
            return null;
        }
    }

    public static WorkerState? Find(string root, string solution)
    {
        var stateRoot = StatePaths.GetStateRoot(root);
        if (!Directory.Exists(stateRoot))
        {
            return null;
        }

        return Directory.EnumerateFiles(stateRoot, "worker.json", SearchOption.AllDirectories)
            .Select(TryRead)
            .Where(static state => state is not null)
            .Cast<WorkerState>()
            .Where(state => string.Equals(state.Root, root, PathGuard.PathComparison) && string.Equals(state.Solution, solution, PathGuard.PathComparison))
            .OrderByDescending(static state => state.StartedAtUtc)
            .FirstOrDefault();
    }
}

internal static class WorkerResponses
{
    public static JsonObject Status(WorkerState state)
    {
        return new JsonObject
        {
            ["ok"] = true,
            ["ready"] = state.Ready,
            ["workerKey"] = state.WorkerKey,
            ["pid"] = state.Pid,
            ["port"] = state.Port,
            ["root"] = state.Root,
            ["solution"] = state.Solution,
            ["stateDirectory"] = state.StateDirectory,
            ["startedAtUtc"] = state.StartedAtUtc.ToString("O", CultureInfo.InvariantCulture),
            ["identity"] = JsonSerializer.SerializeToNode(state.Identity, BrokerJson.Options),
            ["capabilities"] = state.Capabilities?.DeepClone(),
        };
    }

    public static JsonObject Stopped(WorkerState state)
    {
        return new JsonObject
        {
            ["ok"] = true,
            ["stopped"] = true,
            ["workerKey"] = state.WorkerKey,
            ["root"] = state.Root,
            ["solution"] = state.Solution,
        };
    }
}

internal static class StatePaths
{
    public static string GetStateRoot(string root) => Path.Combine(root, "artifacts", "oca-lsp");

    public static string GetWorkerDirectory(string root, string workerKey) => Path.Combine(GetStateRoot(root), workerKey);

    public static string GetStatePath(string stateDirectory) => Path.Combine(stateDirectory, "worker.json");

    public static string GetTokenPath(string stateDirectory) => Path.Combine(stateDirectory, "token");

    public static string GetLogPath(string stateDirectory) => Path.Combine(stateDirectory, "worker.log");

    public static string CanonicalizeDirectory(string path, string root)
    {
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path.Trim().Trim('"'), root));
    }

    public static void EnsurePrivateDirectory(string path)
    {
        Directory.CreateDirectory(path);
        TrySetUnixMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    public static void TrySetUnixMode(string path, UnixFileMode mode)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        try
        {
            File.SetUnixFileMode(path, mode);
        }
        catch
        {
            // Best-effort on filesystems that do not expose Unix modes.
        }
    }
}

internal static class TokenStore
{
    public static string CreateOrRead(string path)
    {
        if (File.Exists(path))
        {
            return Read(path);
        }

        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        File.WriteAllText(path, token, Encoding.ASCII);
        StatePaths.TrySetUnixMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        return token;
    }

    public static string Read(string path)
    {
        if (!File.Exists(path))
        {
            throw new ToolFailureException("tokenMissing", "Broker worker token file is missing. Run ensure again after inspecting stale state.", "worker-token-missing");
        }

        return File.ReadAllText(path, Encoding.ASCII).Trim();
    }
}

internal static class PathGuard
{
    public static StringComparison PathComparison => OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    public static string CanonicalizeRoot(string root)
    {
        var full = NormalizeDirectory(Path.GetFullPath(Unquote(root)));
        if (!Directory.Exists(full))
        {
            throw new ToolFailureException("rootNotFound", $"Root directory does not exist: {full}", "root-not-found");
        }

        return full;
    }

    public static string CanonicalizeSolution(string root, string solution)
    {
        var full = Path.GetFullPath(Unquote(solution), root);
        if (!IsUnderRoot(root, full) || !File.Exists(full) || !string.Equals(Path.GetExtension(full), ".sln", StringComparison.OrdinalIgnoreCase))
        {
            throw new ToolFailureException("solutionOutsideRoot", "Solution must be an existing .sln file under the broker root.", "solution-outside-root");
        }

        return full;
    }

    public static string CanonicalizeTargetFile(string root, string file)
    {
        var full = Path.GetFullPath(Unquote(file), root);
        if (!IsUnderRoot(root, full) || !File.Exists(full) || !string.Equals(Path.GetExtension(full), ".cs", StringComparison.OrdinalIgnoreCase))
        {
            throw new ToolFailureException("targetOutsideRoot", "Target file must be an existing .cs file under the broker root.", "target-outside-root");
        }

        return full;
    }

    public static bool IsUnderRoot(string root, string candidate)
    {
        var normalizedRoot = NormalizeDirectory(root);
        var normalizedCandidate = Path.GetFullPath(candidate);
        return string.Equals(normalizedRoot, NormalizeDirectory(normalizedCandidate), PathComparison)
            || normalizedCandidate.StartsWith(normalizedRoot + Path.DirectorySeparatorChar, PathComparison)
            || normalizedCandidate.StartsWith(normalizedRoot + Path.AltDirectorySeparatorChar, PathComparison);
    }

    public static string RootRelativePath(string root, string path)
    {
        return IsUnderRoot(root, path) ? Path.GetRelativePath(root, path).Replace(Path.DirectorySeparatorChar, '/') : path;
    }

    public static string FileUri(string path) => new Uri(path).AbsoluteUri;

    public static string? PathFromUri(string? uri)
    {
        if (string.IsNullOrWhiteSpace(uri) || !Uri.TryCreate(uri, UriKind.Absolute, out var parsed) || !parsed.IsFile)
        {
            return null;
        }

        return parsed.LocalPath;
    }

    private static string NormalizeDirectory(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));

    private static string Unquote(string value) => value.Trim().Trim('"');
}

internal static class CommandProbe
{
    public static string ResolveCommandPath(string command)
    {
        if (Path.IsPathRooted(command) && File.Exists(command))
        {
            return Path.GetFullPath(command);
        }

        var path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        var extensions = OperatingSystem.IsWindows()
            ? (Environment.GetEnvironmentVariable("PATHEXT") ?? ".EXE;.CMD;.BAT").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            : [string.Empty];

        foreach (var directory in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            foreach (var extension in extensions)
            {
                var candidate = Path.Combine(directory, command + extension);
                if (File.Exists(candidate))
                {
                    return Path.GetFullPath(candidate);
                }
            }
        }

        throw new ToolFailureException("csharpLsUnavailable", "Unable to resolve csharp-ls on PATH. Install csharp-ls or add a repo-local resolution path before running ensure.", "csharp-ls-unavailable");
    }

    public static async Task<string> VerifyDotnet10Async(string root, CancellationToken cancellationToken)
    {
        var dotnet = ResolveCommandPath("dotnet");
        var sdks = await InvokeTextAsync(dotnet, ["--list-sdks"], root, "dotnetUnavailable", "Unable to run dotnet --list-sdks.", cancellationToken).ConfigureAwait(false);
        if (!sdks.Split('\n').Any(static line => line.TrimStart().StartsWith("10.", StringComparison.Ordinal)))
        {
            throw new ToolFailureException("dotnet10Unavailable", ".NET 10 SDK was not found in dotnet --list-sdks output.", "dotnet-10-sdk-unavailable");
        }

        return await InvokeTextAsync(dotnet, ["--version"], root, "dotnetUnavailable", "Unable to run dotnet --version.", cancellationToken).ConfigureAwait(false);
    }

    public static async Task<string> InvokeTextAsync(string fileName, IReadOnlyList<string> args, string workingDirectory, string code, string failureMessage, CancellationToken cancellationToken)
    {
        using var process = new Process();
        process.StartInfo.FileName = fileName;
        process.StartInfo.WorkingDirectory = workingDirectory;
        process.StartInfo.UseShellExecute = false;
        process.StartInfo.RedirectStandardOutput = true;
        process.StartInfo.RedirectStandardError = true;
        foreach (var arg in args)
        {
            process.StartInfo.ArgumentList.Add(arg);
        }

        try
        {
            process.Start();
        }
        catch (Exception exception)
        {
            throw new ToolFailureException(code, $"{failureMessage} {exception.Message}", code);
        }

        var outputTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var errorTask = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        var output = await outputTask.ConfigureAwait(false);
        var error = await errorTask.ConfigureAwait(false);
        if (process.ExitCode != 0)
        {
            throw new ToolFailureException(code, $"{failureMessage} Exit code {process.ExitCode}: {Trim(error)}", code);
        }

        return Trim(output);
    }

    private static string Trim(string value)
    {
        value = value.Trim();
        return value.Length <= 512 ? value : value[..512];
    }
}

internal sealed class WorkerHttpServer : IDisposable
{
    private readonly TcpListener _listener;
    private readonly string _token;
    private readonly WorkerLog _log;
    private readonly Dictionary<string, Func<JsonObject?, Task<JsonObject>>> _handlers = new(StringComparer.OrdinalIgnoreCase);

    public WorkerHttpServer(IPAddress address, string token, WorkerLog log)
    {
        _token = token;
        _log = log;
        _listener = new TcpListener(address, 0);
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
    }

    public int Port { get; }

    public void Map(string name, Func<JsonObject?, Task<JsonObject>> handler) => _handlers[name] = handler;

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            var client = await _listener.AcceptTcpClientAsync(cancellationToken).ConfigureAwait(false);
            _ = Task.Run(() => HandleClientAsync(client, cancellationToken), cancellationToken);
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken cancellationToken)
    {
        using var _ = client;
        try
        {
            var request = await HttpRequest.ReadAsync(client.GetStream(), cancellationToken).ConfigureAwait(false);
            var security = LoopbackSecurity.Validate(client.Client.RemoteEndPoint, request.Headers, _token);
            if (!security.Accepted)
            {
                await HttpResponse.WriteAsync(client.GetStream(), security.StatusCode, BrokerJson.Error(security.Code, security.Message, security.Code), cancellationToken).ConfigureAwait(false);
                return;
            }

            if (!string.Equals(request.Method, "POST", StringComparison.OrdinalIgnoreCase))
            {
                await HttpResponse.WriteAsync(client.GetStream(), 405, BrokerJson.Error("methodNotAllowed", "Broker IPC accepts POST only.", null), cancellationToken).ConfigureAwait(false);
                return;
            }

            var path = request.Path.Trim('/');
            if (!_handlers.TryGetValue(path, out var handler))
            {
                await HttpResponse.WriteAsync(client.GetStream(), 404, BrokerJson.Error("unknownCommand", "Unknown broker worker command.", null), cancellationToken).ConfigureAwait(false);
                return;
            }

            var payload = string.IsNullOrWhiteSpace(request.Body) ? null : JsonNode.Parse(request.Body)?.AsObject();
            var response = await handler(payload).ConfigureAwait(false);
            await HttpResponse.WriteAsync(client.GetStream(), 200, response, cancellationToken).ConfigureAwait(false);
        }
        catch (ToolFailureException exception)
        {
            await _log.WriteAsync($"request failed: {exception.Code}: {exception.Message}").ConfigureAwait(false);
            await HttpResponse.WriteAsync(client.GetStream(), 200, BrokerJson.Error(exception.Code, exception.Message, exception.Blocker), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            await _log.WriteAsync($"request unexpected failure: {exception.Message}").ConfigureAwait(false);
            await HttpResponse.WriteAsync(client.GetStream(), 500, BrokerJson.Error("workerFailure", exception.Message, null), cancellationToken).ConfigureAwait(false);
        }
    }

    public void Dispose() => _listener.Stop();
}

internal sealed record SecurityDecision(bool Accepted, int StatusCode, string Code, string Message);

internal static class LoopbackSecurity
{
    public const string TokenHeader = "X-Oca-Lsp-Token";

    public static SecurityDecision Validate(EndPoint? remoteEndPoint, IReadOnlyDictionary<string, string> headers, string expectedToken)
    {
        if (remoteEndPoint is not IPEndPoint ip || !IPAddress.IsLoopback(ip.Address))
        {
            return new SecurityDecision(false, 403, "nonLoopbackRejected", "Broker IPC only accepts loopback clients.");
        }

        if (!headers.TryGetValue("Host", out var host) || !IsAllowedHost(host))
        {
            return new SecurityDecision(false, 403, "hostRejected", "Broker IPC rejected an unexpected Host header.");
        }

        if (headers.ContainsKey("Origin"))
        {
            return new SecurityDecision(false, 403, "originRejected", "Broker IPC rejects browser-style Origin requests.");
        }

        if (!headers.TryGetValue(TokenHeader, out var token) || !FixedTimeEquals(token, expectedToken))
        {
            return new SecurityDecision(false, 401, "tokenRejected", "Broker IPC token is missing or invalid.");
        }

        return new SecurityDecision(true, 200, "ok", "ok");
    }

    private static bool IsAllowedHost(string host)
    {
        var normalized = host.Trim();
        if (normalized.StartsWith("[::1]", StringComparison.OrdinalIgnoreCase))
        {
            return normalized.Length == 5 || normalized[5] == ':';
        }

        var withoutPort = normalized;
        var colon = normalized.LastIndexOf(':');
        if (colon > -1 && normalized.Count(static c => c == ':') == 1)
        {
            withoutPort = normalized[..colon];
        }

        return string.Equals(withoutPort, "127.0.0.1", StringComparison.OrdinalIgnoreCase)
            || string.Equals(withoutPort, "localhost", StringComparison.OrdinalIgnoreCase)
            || string.Equals(withoutPort, "::1", StringComparison.OrdinalIgnoreCase);
    }

    private static bool FixedTimeEquals(string left, string right)
    {
        var leftBytes = Encoding.UTF8.GetBytes(left);
        var rightBytes = Encoding.UTF8.GetBytes(right);
        return leftBytes.Length == rightBytes.Length && CryptographicOperations.FixedTimeEquals(leftBytes, rightBytes);
    }
}

internal sealed record HttpRequest(string Method, string Path, Dictionary<string, string> Headers, string Body)
{
    public static async Task<HttpRequest> ReadAsync(Stream stream, CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(stream, Encoding.ASCII, detectEncodingFromByteOrderMarks: false, bufferSize: 4096, leaveOpen: true);
        var requestLine = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false) ?? throw new IOException("Missing request line.");
        var parts = requestLine.Split(' ', 3);
        if (parts.Length < 2)
        {
            throw new IOException("Malformed request line.");
        }

        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string? line;
        while (!string.IsNullOrEmpty(line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false)))
        {
            var separator = line.IndexOf(':', StringComparison.Ordinal);
            if (separator > 0)
            {
                headers[line[..separator]] = line[(separator + 1)..].Trim();
            }
        }

        var length = headers.TryGetValue("Content-Length", out var rawLength) && int.TryParse(rawLength, NumberStyles.None, CultureInfo.InvariantCulture, out var parsedLength)
            ? parsedLength
            : 0;
        var buffer = new char[length];
        var read = 0;
        while (read < length)
        {
            var count = await reader.ReadAsync(buffer.AsMemory(read, length - read), cancellationToken).ConfigureAwait(false);
            if (count == 0)
            {
                break;
            }

            read += count;
        }

        return new HttpRequest(parts[0], parts[1], headers, new string(buffer, 0, read));
    }
}

internal static class HttpResponse
{
    public static async Task WriteAsync(Stream stream, int statusCode, JsonObject payload, CancellationToken cancellationToken)
    {
        var body = Encoding.UTF8.GetBytes(payload.ToJsonString(BrokerJson.Options));
        var reason = statusCode switch
        {
            200 => "OK",
            401 => "Unauthorized",
            403 => "Forbidden",
            404 => "Not Found",
            405 => "Method Not Allowed",
            _ => "Internal Server Error",
        };
        var header = Encoding.ASCII.GetBytes($"HTTP/1.1 {statusCode} {reason}\r\nContent-Type: application/json\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n");
        await stream.WriteAsync(header, cancellationToken).ConfigureAwait(false);
        await stream.WriteAsync(body, cancellationToken).ConfigureAwait(false);
    }
}

internal static class WorkerClient
{
    public static async Task<JsonObject?> TryPostAsync(WorkerState state, string token, string command, JsonObject? payload, CancellationToken cancellationToken)
    {
        try
        {
            return await PostAsync(state, token, command, payload, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            return null;
        }
    }

    public static async Task<JsonObject> PostAsync(WorkerState state, string token, string command, JsonObject? payload, CancellationToken cancellationToken)
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri($"http://127.0.0.1:{state.Port}/{command}"));
        request.Headers.TryAddWithoutValidation(LoopbackSecurity.TokenHeader, token);
        request.Content = new StringContent((payload ?? new JsonObject()).ToJsonString(BrokerJson.Options), Encoding.UTF8, "application/json");
        using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        var json = JsonNode.Parse(body)?.AsObject() ?? BrokerJson.Error("invalidWorkerResponse", "Worker returned invalid JSON.", null);
        if (json["ok"]?.GetValue<bool>() == true)
        {
            return json;
        }

        var error = json["error"]?.AsObject();
        throw new ToolFailureException(error?["code"]?.GetValue<string>() ?? "workerRejected", error?["message"]?.GetValue<string>() ?? "Worker rejected the request.", error?["blocker"]?.GetValue<string>());
    }
}

internal sealed class CSharpLspClient : IDisposable
{
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(10);
    private readonly string _root;
    private readonly string _solution;
    private readonly WorkerIdentity _identity;
    private readonly WorkerLog _log;
    private readonly ConcurrentDictionary<long, PendingRequest> _pending = new();
    private readonly ConcurrentDictionary<string, JsonArray> _diagnostics = new(PathGuard.PathComparison == StringComparison.OrdinalIgnoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
    private readonly DocumentSyncTracker _documentTracker = new();
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private readonly SemaphoreSlim _requestLock = new(1, 1);
    private readonly Dictionary<string, DateTimeOffset> _workspaceStamps = new(PathGuard.PathComparison == StringComparison.OrdinalIgnoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
    private Process? _process;
    private Stream? _input;
    private Stream? _output;
    private long _nextRequestId;
    private bool _stopped;

    public CSharpLspClient(string root, string solution, WorkerIdentity identity, WorkerLog log)
    {
        _root = root;
        _solution = solution;
        _identity = identity;
        _log = log;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        CaptureWorkspaceStamps();
        _process = new Process
        {
            StartInfo =
            {
                FileName = _identity.ServerPath,
                WorkingDirectory = _root,
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            },
            EnableRaisingEvents = true,
        };
        foreach (var argument in _identity.ServerArguments)
        {
            _process.StartInfo.ArgumentList.Add(argument);
        }

        _process.Start();
        _input = _process.StandardInput.BaseStream;
        _output = _process.StandardOutput.BaseStream;
        _ = Task.Run(() => ReadLoopAsync(cancellationToken), cancellationToken);
        _ = Task.Run(() => DrainErrorAsync(_process, cancellationToken), cancellationToken);

        var initialize = await SendRequestAsync("initialize", LspProtocol.CreateInitializeParams(_root), cancellationToken).ConfigureAwait(false);
        var capabilities = initialize?["capabilities"]?.AsObject() ?? throw new ToolFailureException("initializeFailed", "LSP initialize response did not include capabilities.", "lsp-initialize-missing-capabilities");
        var encoding = capabilities["positionEncoding"]?.GetValue<string>();
        if (!string.IsNullOrWhiteSpace(encoding) && !string.Equals(encoding, "utf-16", StringComparison.OrdinalIgnoreCase))
        {
            throw new ToolFailureException("unsupportedPositionEncoding", $"csharp-ls negotiated unsupported position encoding '{encoding}'.", "unsupported-position-encoding");
        }

        await SendNotificationAsync("initialized", new JsonObject(), cancellationToken).ConfigureAwait(false);
    }

    public async Task<JsonObject> ReadinessProbeAsync(CancellationToken cancellationToken)
    {
        var firstFile = EnumerateCSharpFiles().FirstOrDefault();
        if (firstFile is not null)
        {
            await SyncDocumentsAsync(firstFile, cancellationToken).ConfigureAwait(false);
            _ = await SendRequestAsync("textDocument/documentSymbol", LspProtocol.TextDocumentParams(firstFile), cancellationToken).ConfigureAwait(false);
        }

        return new JsonObject
        {
            ["positionEncoding"] = "utf-16",
            ["diagnosticsMode"] = "publishDiagnostics",
            ["readinessProbeFile"] = firstFile is null ? null : PathGuard.RootRelativePath(_root, firstFile),
        };
    }

    public async Task<JsonObject> DocumentSymbolsAsync(string file, CancellationToken cancellationToken)
    {
        var canonical = PathGuard.CanonicalizeTargetFile(_root, file);
        await SyncDocumentsAsync(canonical, cancellationToken).ConfigureAwait(false);
        var result = await SendRequestAsync("textDocument/documentSymbol", LspProtocol.TextDocumentParams(canonical), cancellationToken).ConfigureAwait(false);
        return LspOutputFormatter.DocumentSymbols(_root, canonical, result);
    }

    public async Task<JsonObject> HoverAsync(string file, LspPosition position, CancellationToken cancellationToken)
    {
        var canonical = PathGuard.CanonicalizeTargetFile(_root, file);
        await SyncDocumentsAsync(canonical, cancellationToken).ConfigureAwait(false);
        var result = await SendRequestAsync("textDocument/hover", LspProtocol.TextDocumentPositionParams(canonical, position), cancellationToken).ConfigureAwait(false);
        return LspOutputFormatter.Hover(_root, canonical, position, result);
    }

    public async Task<JsonObject> DefinitionAsync(string file, LspPosition position, CancellationToken cancellationToken)
    {
        var canonical = PathGuard.CanonicalizeTargetFile(_root, file);
        await SyncDocumentsAsync(canonical, cancellationToken).ConfigureAwait(false);
        var result = await SendRequestAsync("textDocument/definition", LspProtocol.TextDocumentPositionParams(canonical, position), cancellationToken).ConfigureAwait(false);
        return LspOutputFormatter.Locations("definition", _root, canonical, position, result);
    }

    public async Task<JsonObject> ReferencesAsync(string file, LspPosition position, CancellationToken cancellationToken)
    {
        var canonical = PathGuard.CanonicalizeTargetFile(_root, file);
        await SyncDocumentsAsync(canonical, cancellationToken).ConfigureAwait(false);
        var result = await SendRequestAsync("textDocument/references", LspProtocol.ReferenceParams(canonical, position), cancellationToken).ConfigureAwait(false);
        return LspOutputFormatter.Locations("references", _root, canonical, position, result);
    }

    public async Task<JsonObject> DiagnosticsAsync(string file, CancellationToken cancellationToken)
    {
        var canonical = PathGuard.CanonicalizeTargetFile(_root, file);
        await SyncDocumentsAsync(canonical, cancellationToken).ConfigureAwait(false);
        await Task.Delay(500, cancellationToken).ConfigureAwait(false);
        _diagnostics.TryGetValue(canonical, out var diagnostics);
        return LspOutputFormatter.Diagnostics(_root, canonical, diagnostics ?? []);
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_stopped)
        {
            return;
        }

        try
        {
            await SendRequestAsync("shutdown", null, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            await _log.WriteAsync($"shutdown failed: {exception.Message}").ConfigureAwait(false);
        }

        try
        {
            await SendNotificationAsync("exit", null, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            await _log.WriteAsync($"exit failed: {exception.Message}").ConfigureAwait(false);
            throw new ToolFailureException("lspExitFailed", "Failed to send LSP exit notification after shutdown; worker state is uncertain.", "lsp-exit-failed");
        }

        _stopped = true;
    }

    private async Task<JsonNode?> SendRequestAsync(string method, JsonNode? parameters, CancellationToken cancellationToken)
    {
        await _requestLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var id = Interlocked.Increment(ref _nextRequestId);
            var request = new JsonObject
            {
                ["jsonrpc"] = "2.0",
                ["id"] = id,
                ["method"] = method,
                ["params"] = parameters?.DeepClone(),
            };
            var pending = new PendingRequest(method);
            _pending[id] = pending;
            await WriteJsonAsync(request, cancellationToken).ConfigureAwait(false);
            var completed = await Task.WhenAny(pending.Task, Task.Delay(RequestTimeout, cancellationToken)).ConfigureAwait(false);
            if (completed != pending.Task)
            {
                await SendNotificationAsync("$/cancelRequest", new JsonObject { ["id"] = id }, CancellationToken.None).ConfigureAwait(false);
                _pending.TryRemove(id, out _);
                throw new ToolFailureException("lspRequestTimeout", $"LSP request '{method}' timed out and was cancelled. Worker state is uncertain; stop and ensure again before trusting semantic results.", "lsp-request-timeout");
            }

            return await pending.Task.ConfigureAwait(false);
        }
        finally
        {
            _requestLock.Release();
        }
    }

    private async Task SendNotificationAsync(string method, JsonNode? parameters, CancellationToken cancellationToken)
    {
        var notification = new JsonObject
        {
            ["jsonrpc"] = "2.0",
            ["method"] = method,
        };
        if (parameters is not null)
        {
            notification["params"] = parameters.DeepClone();
        }

        await WriteJsonAsync(notification, cancellationToken).ConfigureAwait(false);
    }

    private async Task WriteJsonAsync(JsonObject message, CancellationToken cancellationToken)
    {
        if (_input is null)
        {
            throw new ToolFailureException("lspNotStarted", "LSP process is not started.");
        }

        await _sendLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await JsonRpcFraming.WriteAsync(_input, message, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    private async Task ReadLoopAsync(CancellationToken cancellationToken)
    {
        if (_output is null)
        {
            return;
        }

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var message = await JsonRpcFraming.ReadAsync(_output, cancellationToken).ConfigureAwait(false);
                if (message is null)
                {
                    return;
                }

                await DispatchIncomingAsync(message, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception exception)
        {
            await _log.WriteAsync($"lsp read loop ended: {exception.Message}").ConfigureAwait(false);
        }
    }

    private async Task DispatchIncomingAsync(JsonObject message, CancellationToken cancellationToken)
    {
        if (message["id"] is not null && message["method"] is null)
        {
            var id = message["id"]!.GetValue<long>();
            if (_pending.TryRemove(id, out var pending))
            {
                if (message["error"] is JsonObject error)
                {
                    pending.Fail(new ToolFailureException("lspRequestFailed", $"LSP request '{pending.Method}' failed: {error["message"]?.GetValue<string>() ?? "unknown error"}"));
                }
                else
                {
                    pending.Complete(message["result"]?.DeepClone());
                }
            }
            return;
        }

        var method = message["method"]?.GetValue<string>();
        if (string.IsNullOrWhiteSpace(method))
        {
            return;
        }

        if (message["id"] is not null)
        {
            var response = ServerRequestPolicy.CreateResponse(message);
            await WriteJsonAsync(response, cancellationToken).ConfigureAwait(false);
            return;
        }

        if (string.Equals(method, "textDocument/publishDiagnostics", StringComparison.Ordinal))
        {
            var uri = message["params"]?["uri"]?.GetValue<string>();
            var path = PathGuard.PathFromUri(uri);
            if (path is not null && PathGuard.IsUnderRoot(_root, path))
            {
                _diagnostics[path] = message["params"]?["diagnostics"]?.AsArray()?.DeepClone().AsArray() ?? [];
            }
        }
    }

    private async Task SyncDocumentsAsync(string targetFile, CancellationToken cancellationToken)
    {
        EnsureWorkspaceFresh();
        foreach (var file in EnumerateCSharpFiles().Append(targetFile).Distinct(PathGuard.PathComparison == StringComparison.OrdinalIgnoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal))
        {
            var text = await File.ReadAllTextAsync(file, Encoding.UTF8, cancellationToken).ConfigureAwait(false);
            var message = _documentTracker.Update(file, PathGuard.FileUri(file), text);
            if (message is null)
            {
                continue;
            }

            await SendNotificationAsync(message.Method, message.Parameters, cancellationToken).ConfigureAwait(false);
        }
    }

    private IEnumerable<string> EnumerateCSharpFiles()
    {
        return Directory.EnumerateFiles(_root, "*.cs", SearchOption.AllDirectories)
            .Where(path => !IsIgnoredPath(path));
    }

    private bool IsIgnoredPath(string path)
    {
        var relative = PathGuard.RootRelativePath(_root, path);
        var parts = relative.Split('/', StringSplitOptions.RemoveEmptyEntries);
        return parts.Any(static part => string.Equals(part, ".git", StringComparison.OrdinalIgnoreCase)
            || string.Equals(part, "bin", StringComparison.OrdinalIgnoreCase)
            || string.Equals(part, "obj", StringComparison.OrdinalIgnoreCase)
            || string.Equals(part, "artifacts", StringComparison.OrdinalIgnoreCase)
            || string.Equals(part, "node_modules", StringComparison.OrdinalIgnoreCase));
    }

    private void CaptureWorkspaceStamps()
    {
        _workspaceStamps.Clear();
        foreach (var path in EnumerateWorkspaceFiles())
        {
            _workspaceStamps[path] = File.GetLastWriteTimeUtc(path);
        }
    }

    private void EnsureWorkspaceFresh()
    {
        var current = EnumerateWorkspaceFiles().ToDictionary(path => path, File.GetLastWriteTimeUtc, PathGuard.PathComparison == StringComparison.OrdinalIgnoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        if (current.Count != _workspaceStamps.Count || current.Any(pair => !_workspaceStamps.TryGetValue(pair.Key, out var stamp) || stamp != pair.Value))
        {
            throw new ToolFailureException("workspaceChanged", "Solution/project/build/config files changed after worker startup. Stop and ensure again before semantic queries.", "workspace-structure-changed");
        }
    }

    private IEnumerable<string> EnumerateWorkspaceFiles()
    {
        yield return _solution;
        foreach (var file in Directory.EnumerateFiles(_root, "*.csproj", SearchOption.AllDirectories).Where(path => !IsIgnoredPath(path)))
        {
            yield return file;
        }

        foreach (var name in new[] { "Directory.Build.props", "Directory.Build.targets", "Directory.Packages.props", "global.json", "NuGet.config", ".editorconfig" })
        {
            var path = Path.Combine(_root, name);
            if (File.Exists(path))
            {
                yield return path;
            }
        }
    }

    private async Task DrainErrorAsync(Process process, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested && !process.HasExited)
        {
            var line = await process.StandardError.ReadLineAsync(cancellationToken).ConfigureAwait(false);
            if (line is null)
            {
                return;
            }

            await _log.WriteAsync(line).ConfigureAwait(false);
        }
    }

    public void Dispose()
    {
        _sendLock.Dispose();
        _requestLock.Dispose();
        _process?.Dispose();
    }

    private sealed class PendingRequest
    {
        private readonly TaskCompletionSource<JsonNode?> _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public PendingRequest(string method) => Method = method;

        public string Method { get; }

        public Task<JsonNode?> Task => _completion.Task;

        public void Complete(JsonNode? result) => _completion.TrySetResult(result);

        public void Fail(Exception exception) => _completion.TrySetException(exception);
    }
}

internal sealed record DocumentSyncMessage(string Method, JsonObject Parameters);

internal sealed class DocumentSyncTracker
{
    private readonly Dictionary<string, SyncedDocument> _documents = new(PathGuard.PathComparison == StringComparison.OrdinalIgnoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

    public DocumentSyncMessage? Update(string file, string uri, string text)
    {
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
        if (!_documents.TryGetValue(file, out var existing))
        {
            var version = 1;
            _documents[file] = new SyncedDocument(version, hash);
            return new DocumentSyncMessage("textDocument/didOpen", new JsonObject
            {
                ["textDocument"] = new JsonObject
                {
                    ["uri"] = uri,
                    ["languageId"] = "csharp",
                    ["version"] = version,
                    ["text"] = text,
                },
            });
        }

        if (string.Equals(existing.Hash, hash, StringComparison.Ordinal))
        {
            return null;
        }

        var nextVersion = existing.Version + 1;
        _documents[file] = new SyncedDocument(nextVersion, hash);
        return new DocumentSyncMessage("textDocument/didChange", new JsonObject
        {
            ["textDocument"] = new JsonObject
            {
                ["uri"] = uri,
                ["version"] = nextVersion,
            },
            ["contentChanges"] = new JsonArray
            {
                new JsonObject { ["text"] = text },
            },
        });
    }

    private sealed record SyncedDocument(int Version, string Hash);
}

internal static class LspProtocol
{
    public static JsonObject CreateInitializeParams(string root)
    {
        var rootUri = PathGuard.FileUri(root + Path.DirectorySeparatorChar);
        return new JsonObject
        {
            ["processId"] = Environment.ProcessId,
            ["clientInfo"] = new JsonObject
            {
                ["name"] = "OpenCodeAvalonia.LspBroker",
                ["version"] = "0.1",
            },
            ["rootUri"] = rootUri,
            ["workspaceFolders"] = new JsonArray
            {
                new JsonObject
                {
                    ["uri"] = rootUri,
                    ["name"] = Path.GetFileName(root),
                },
            },
            ["capabilities"] = new JsonObject
            {
                ["general"] = new JsonObject
                {
                    ["positionEncodings"] = new JsonArray("utf-16"),
                },
                ["workspace"] = new JsonObject
                {
                    ["workspaceFolders"] = true,
                    ["configuration"] = false,
                    ["applyEdit"] = false,
                    ["didChangeConfiguration"] = new JsonObject { ["dynamicRegistration"] = false },
                    ["didChangeWatchedFiles"] = new JsonObject { ["dynamicRegistration"] = false },
                    ["symbol"] = new JsonObject { ["dynamicRegistration"] = false },
                },
                ["window"] = new JsonObject
                {
                    ["workDoneProgress"] = false,
                },
                ["textDocument"] = new JsonObject
                {
                    ["synchronization"] = new JsonObject
                    {
                        ["dynamicRegistration"] = false,
                        ["willSave"] = false,
                        ["willSaveWaitUntil"] = false,
                        ["didSave"] = false,
                    },
                    ["documentSymbol"] = new JsonObject
                    {
                        ["dynamicRegistration"] = false,
                        ["hierarchicalDocumentSymbolSupport"] = true,
                    },
                    ["hover"] = new JsonObject
                    {
                        ["dynamicRegistration"] = false,
                        ["contentFormat"] = new JsonArray("plaintext", "markdown"),
                    },
                    ["definition"] = new JsonObject
                    {
                        ["dynamicRegistration"] = false,
                        ["linkSupport"] = true,
                    },
                    ["references"] = new JsonObject
                    {
                        ["dynamicRegistration"] = false,
                    },
                    ["publishDiagnostics"] = new JsonObject
                    {
                        ["relatedInformation"] = true,
                        ["versionSupport"] = true,
                    },
                },
            },
        };
    }

    public static JsonObject TextDocumentParams(string file)
    {
        return new JsonObject
        {
            ["textDocument"] = new JsonObject { ["uri"] = PathGuard.FileUri(file) },
        };
    }

    public static JsonObject TextDocumentPositionParams(string file, LspPosition position)
    {
        var parameters = TextDocumentParams(file);
        parameters["position"] = new JsonObject
        {
            ["line"] = position.Line,
            ["character"] = position.Character,
        };
        return parameters;
    }

    public static JsonObject ReferenceParams(string file, LspPosition position)
    {
        var parameters = TextDocumentPositionParams(file, position);
        parameters["context"] = new JsonObject { ["includeDeclaration"] = true };
        return parameters;
    }
}

internal static class ServerRequestPolicy
{
    public static JsonObject CreateResponse(JsonObject request)
    {
        var id = request["id"]?.DeepClone();
        var method = request["method"]?.GetValue<string>() ?? string.Empty;
        JsonNode? result = method switch
        {
            "workspace/configuration" => new JsonArray(),
            "client/registerCapability" => null,
            "window/showMessageRequest" => null,
            "workspace/applyEdit" => new JsonObject
            {
                ["applied"] = false,
                ["failureReason"] = "OpenCodeAvalonia.LspBroker does not allow server-initiated workspace edits.",
            },
            var value when value.StartsWith("window/", StringComparison.Ordinal) => null,
            _ => null,
        };

        if (method is "workspace/configuration" or "client/registerCapability" or "window/showMessageRequest" or "workspace/applyEdit" || method.StartsWith("window/", StringComparison.Ordinal))
        {
            return new JsonObject
            {
                ["jsonrpc"] = "2.0",
                ["id"] = id,
                ["result"] = result,
            };
        }

        return new JsonObject
        {
            ["jsonrpc"] = "2.0",
            ["id"] = id,
            ["error"] = new JsonObject
            {
                ["code"] = -32601,
                ["message"] = $"Server request '{method}' is not supported by OpenCodeAvalonia.LspBroker.",
            },
        };
    }
}

internal static class LspOutputFormatter
{
    private const int MaxItems = 200;
    private const int MaxText = 4000;

    public static JsonObject DocumentSymbols(string root, string file, JsonNode? result)
    {
        var items = new JsonArray();
        var truncated = false;
        var count = 0;
        if (result is JsonArray array)
        {
            foreach (var symbol in array)
            {
                var formatted = FormatSymbol(root, symbol?.AsObject(), file, ref count, ref truncated);
                if (formatted is null)
                {
                    break;
                }

                items.Add(formatted);
            }
        }

        return Success("document-symbols", root, file, new JsonObject { ["symbols"] = items }, truncated);
    }

    public static JsonObject Hover(string root, string file, LspPosition position, JsonNode? result)
    {
        var text = ExtractHoverText(result);
        var truncated = text.Length > MaxText;
        if (truncated)
        {
            text = text[..MaxText];
        }

        return Success("hover", root, file, new JsonObject
        {
            ["position"] = PositionToJson(position),
            ["text"] = text,
            ["range"] = FormatRange(result?["range"]?.AsObject()),
        }, truncated);
    }

    public static JsonObject Locations(string command, string root, string file, LspPosition position, JsonNode? result)
    {
        var locations = new JsonArray();
        var truncated = false;
        foreach (var location in EnumerateLocations(result))
        {
            if (locations.Count >= MaxItems)
            {
                truncated = true;
                break;
            }

            locations.Add(FormatLocation(root, location));
        }

        return Success(command, root, file, new JsonObject
        {
            ["position"] = PositionToJson(position),
            ["locations"] = locations,
        }, truncated);
    }

    public static JsonObject Diagnostics(string root, string file, JsonArray diagnostics)
    {
        var items = new JsonArray();
        var truncated = false;
        foreach (var diagnostic in diagnostics)
        {
            if (items.Count >= MaxItems)
            {
                truncated = true;
                break;
            }

            var obj = diagnostic?.AsObject();
            var message = obj?["message"]?.GetValue<string>() ?? string.Empty;
            var messageTruncated = message.Length > MaxText;
            if (messageTruncated)
            {
                message = message[..MaxText];
                truncated = true;
            }

            items.Add(new JsonObject
            {
                ["range"] = FormatRange(obj?["range"]?.AsObject()),
                ["severity"] = obj?["severity"]?.DeepClone(),
                ["code"] = obj?["code"]?.DeepClone(),
                ["source"] = obj?["source"]?.DeepClone(),
                ["message"] = message,
            });
        }

        return Success("diagnostics", root, file, new JsonObject { ["diagnostics"] = items }, truncated);
    }

    private static JsonObject Success(string command, string root, string file, JsonObject data, bool truncated)
    {
        return new JsonObject
        {
            ["ok"] = true,
            ["command"] = command,
            ["root"] = root,
            ["file"] = PathGuard.RootRelativePath(root, file),
            ["truncated"] = truncated,
            ["limit"] = MaxItems,
            ["data"] = data,
        };
    }

    private static JsonObject? FormatSymbol(string root, JsonObject? symbol, string fallbackFile, ref int count, ref bool truncated)
    {
        if (count >= MaxItems)
        {
            truncated = true;
            return null;
        }

        count++;
        var location = symbol?["location"]?.AsObject();
        var range = symbol?["range"]?.AsObject() ?? location?["range"]?.AsObject();
        var uri = location?["uri"]?.GetValue<string>();
        var path = PathGuard.PathFromUri(uri) ?? fallbackFile;
        var item = new JsonObject
        {
            ["name"] = symbol?["name"]?.GetValue<string>() ?? string.Empty,
            ["kind"] = symbol?["kind"]?.DeepClone(),
            ["path"] = PathGuard.RootRelativePath(root, path),
            ["range"] = FormatRange(range),
        };
        if (symbol?["children"] is JsonArray children)
        {
            var childArray = new JsonArray();
            foreach (var child in children)
            {
                var formattedChild = FormatSymbol(root, child?.AsObject(), path, ref count, ref truncated);
                if (formattedChild is null)
                {
                    break;
                }

                childArray.Add(formattedChild);
            }

            item["children"] = childArray;
        }

        return item;
    }

    private static IEnumerable<JsonObject> EnumerateLocations(JsonNode? result)
    {
        if (result is JsonObject single)
        {
            yield return single;
            yield break;
        }

        if (result is not JsonArray array)
        {
            yield break;
        }

        foreach (var item in array)
        {
            if (item is JsonObject obj)
            {
                yield return obj;
            }
        }
    }

    private static JsonObject FormatLocation(string root, JsonObject location)
    {
        var uri = location["uri"]?.GetValue<string>() ?? location["targetUri"]?.GetValue<string>();
        var path = PathGuard.PathFromUri(uri) ?? uri ?? string.Empty;
        var range = location["range"]?.AsObject() ?? location["targetSelectionRange"]?.AsObject() ?? location["targetRange"]?.AsObject();
        return new JsonObject
        {
            ["path"] = PathGuard.RootRelativePath(root, path),
            ["range"] = FormatRange(range),
        };
    }

    private static JsonObject? FormatRange(JsonObject? range)
    {
        if (range is null)
        {
            return null;
        }

        return new JsonObject
        {
            ["start"] = FormatPosition(range["start"]?.AsObject()),
            ["end"] = FormatPosition(range["end"]?.AsObject()),
        };
    }

    private static JsonObject? FormatPosition(JsonObject? position)
    {
        if (position is null)
        {
            return null;
        }

        return new JsonObject
        {
            ["line"] = (position["line"]?.GetValue<int>() ?? 0) + 1,
            ["character"] = (position["character"]?.GetValue<int>() ?? 0) + 1,
        };
    }

    private static JsonObject PositionToJson(LspPosition position)
    {
        return new JsonObject
        {
            ["line"] = position.Line + 1,
            ["character"] = position.Character + 1,
        };
    }

    private static string ExtractHoverText(JsonNode? result)
    {
        var contents = result?["contents"];
        if (contents is null)
        {
            return string.Empty;
        }

        if (contents is JsonValue value)
        {
            return value.ToString();
        }

        if (contents is JsonObject obj)
        {
            return obj["value"]?.GetValue<string>() ?? obj.ToJsonString(BrokerJson.Options);
        }

        if (contents is JsonArray array)
        {
            return string.Join("\n", array.Select(static item => item is JsonObject objectItem ? objectItem["value"]?.GetValue<string>() ?? objectItem.ToJsonString(BrokerJson.Options) : item?.ToString()).Where(static item => !string.IsNullOrWhiteSpace(item)));
        }

        return contents.ToJsonString(BrokerJson.Options);
    }
}

internal static class JsonRpcFraming
{
    public static async Task WriteAsync(Stream stream, JsonObject message, CancellationToken cancellationToken)
    {
        var body = Encoding.UTF8.GetBytes(message.ToJsonString(BrokerJson.Options));
        var header = Encoding.ASCII.GetBytes($"Content-Length: {body.Length}\r\n\r\n");
        await stream.WriteAsync(header, cancellationToken).ConfigureAwait(false);
        await stream.WriteAsync(body, cancellationToken).ConfigureAwait(false);
        await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    public static async Task<JsonObject?> ReadAsync(Stream stream, CancellationToken cancellationToken)
    {
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        while (true)
        {
            var line = await ReadAsciiLineAsync(stream, cancellationToken).ConfigureAwait(false);
            if (line is null)
            {
                return null;
            }

            if (line.Length == 0)
            {
                break;
            }

            var separator = line.IndexOf(':', StringComparison.Ordinal);
            if (separator > 0)
            {
                headers[line[..separator]] = line[(separator + 1)..].Trim();
            }
        }

        if (!headers.TryGetValue("Content-Length", out var rawLength) || !int.TryParse(rawLength, NumberStyles.None, CultureInfo.InvariantCulture, out var length))
        {
            throw new IOException("JSON-RPC message missing Content-Length.");
        }

        var buffer = new byte[length];
        var offset = 0;
        while (offset < length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(offset, length - offset), cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                throw new EndOfStreamException("Unexpected end of JSON-RPC body.");
            }

            offset += read;
        }

        return JsonNode.Parse(Encoding.UTF8.GetString(buffer))?.AsObject();
    }

    private static async Task<string?> ReadAsciiLineAsync(Stream stream, CancellationToken cancellationToken)
    {
        var bytes = new List<byte>();
        while (true)
        {
            var buffer = new byte[1];
            var read = await stream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                return bytes.Count == 0 ? null : Encoding.ASCII.GetString(bytes.ToArray());
            }

            if (buffer[0] == '\n')
            {
                if (bytes.Count > 0 && bytes[^1] == '\r')
                {
                    bytes.RemoveAt(bytes.Count - 1);
                }

                return Encoding.ASCII.GetString(bytes.ToArray());
            }

            bytes.Add(buffer[0]);
        }
    }
}

internal static class BrokerJson
{
    public static JsonSerializerOptions Options { get; } = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
    };

    public static JsonObject Error(string code, string message, string? blocker)
    {
        return new JsonObject
        {
            ["ok"] = false,
            ["error"] = new JsonObject
            {
                ["code"] = code,
                ["message"] = message,
                ["blocker"] = blocker,
            },
        };
    }
}

internal sealed class WorkerLog : IAsyncDisposable
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly string _path;

    public WorkerLog(string path)
    {
        _path = path;
    }

    public async Task WriteAsync(string message)
    {
        await _lock.WaitAsync().ConfigureAwait(false);
        try
        {
            await File.AppendAllTextAsync(_path, $"{DateTimeOffset.UtcNow:O} {message}{Environment.NewLine}", Encoding.UTF8).ConfigureAwait(false);
        }
        finally
        {
            _lock.Release();
        }
    }

    public ValueTask DisposeAsync()
    {
        _lock.Dispose();
        return ValueTask.CompletedTask;
    }
}

internal static class ProcessUtilities
{
    public static bool IsProcessRunning(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            return !process.HasExited;
        }
        catch
        {
            return false;
        }
    }
}

internal sealed class ToolFailureException : Exception
{
    public ToolFailureException(string code, string message, string? blocker = null)
        : base(message)
    {
        Code = code;
        Blocker = blocker;
    }

    public string Code { get; }

    public string? Blocker { get; }
}

internal sealed class CommandLineException : Exception
{
    public CommandLineException(string message)
        : base(message)
    {
    }
}
