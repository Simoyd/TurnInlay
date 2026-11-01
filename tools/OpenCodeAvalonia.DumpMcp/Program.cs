using System.Net;
using System.Security.Principal;
using ModelContextProtocol.AspNetCore;
using ModelContextProtocol.Server;

namespace OpenCodeAvalonia.DumpMcp;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        if (args is ["--worker"]) return await AnalyzerWorker.Run();
        if (args is ["--known-value-child"]) return await KnownValueFixture.Child();
        if (args is ["--fixture-capture-worker"]) return await KnownValueFixture.CaptureWorker();
        try
        {
            if (args.Length < 2 || args[0] != "--config") throw new BoundaryException("usage_requires_config_file");
            if (!OperatingSystem.IsWindows() || System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture != System.Runtime.InteropServices.Architecture.X64) throw new BoundaryException("windows_x64_server_required");
            using var user = WindowsIdentity.GetCurrent();
            if (new WindowsPrincipal(user).IsInRole(WindowsBuiltInRole.Administrator)) throw new BoundaryException("run_as_ordinary_user_not_elevated");
            var configuration = ServerConfiguration.Load(args[1]);
            var action = args[2..];
            if (action is ["--cdb", var cdb, .. var remaining])
            {
                SafePaths.Check(cdb);
                configuration = configuration with { CdbPath = cdb };
                action = remaining;
            }
            if (action is not [] and not ["--import-dump", _] and not ["--prepare-fixture"] and not ["--unicode-test"])
                throw new BoundaryException("invalid_startup_action");
            var lockPath = SafePaths.Child(configuration.StateRoot, "server.lock");
            using var ownership = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            if (action is ["--import-dump", var source])
            {
                DumpImport.CopyCompletedDump(configuration, source);
                Console.WriteLine("completed_dump_imported");
                return 0;
            }
            if (action is ["--prepare-fixture"])
            {
                await KnownValueFixture.Prepare(configuration);
                Console.WriteLine("known_value_fixture_completed; Unicode_analysis_proof_not_run");
                return 0;
            }
            if (action is ["--unicode-test"])
            {
                await UnicodeSmoke.Run(configuration);
                return 0;
            }
            var tokenFile = SafePaths.Child(configuration.StateRoot, "bearer-token");
            PrivateFiles.RequirePrivate(tokenFile);
            if (new FileInfo(tokenFile).Length > 128) throw new BoundaryException("invalid_token");
            var token = File.ReadAllText(tokenFile).Trim();
            await using var app = CreateApplication(configuration, token);
            await app.RunAsync();
            return 0;
        }
        catch (Exception ex)
        {
            // No exception stack/message, request body, endpoint secret or dump path in logs.
            Console.Error.WriteLine(ex is BoundaryException boundary ? boundary.Code : "dump_mcp_startup_failed");
            return 1;
        }
    }

    public static WebApplication CreateApplication(ServerConfiguration configuration, string token)
    {
        configuration.Validate();
        var boundary = RequestBoundary.Create(configuration, token);
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { Args = [] });
        builder.Configuration.Sources.Clear();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(server =>
        {
            server.AddServerHeader = false;
            server.Limits.MaxRequestBodySize = 32 * 1024;
            server.Listen(IPAddress.Parse(configuration.BindAddress), configuration.Port);
        });
        builder.Services.AddSingleton(configuration);
        builder.Services.AddSingleton<JobService>();
        builder.Services.AddHostedService(services => services.GetRequiredService<JobService>());
        builder.Services.AddMcpServer()
            .WithHttpTransport(options => options.SessionMode = HttpServerSessionMode.Stateless)
            .WithRequestFilters(filters => filters.AddCallToolFilter(next => async (request, cancellation) =>
            {
                // SDK argument binding otherwise ignores surplus fields. Enforce the actual
                // advertised parameter names before invoking any tool (including no-arg tools).
                if (request.MatchedPrimitive is McpServerTool tool && request.Params?.Arguments is { } arguments)
                {
                    var schema = tool.ProtocolTool.InputSchema;
                    foreach (var name in arguments.Keys)
                        if (!schema.TryGetProperty("properties", out var properties) || !properties.TryGetProperty(name, out _))
                            return DumpTools.Error(new BoundaryException("unexpected_argument"));
                }
                return await next(request, cancellation);
            }))
            .WithTools<DumpTools>();
        var app = builder.Build();
        app.Use(boundary);
        app.MapMcp("/mcp");
        return app;
    }
}
