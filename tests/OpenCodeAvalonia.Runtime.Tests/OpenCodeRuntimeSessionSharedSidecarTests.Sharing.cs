using OpenCodeAvalonia.Core;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed partial class OpenCodeRuntimeSessionSharedSidecarTests
{
    [Theory]
    [InlineData(OpenCodeRuntimeAcquisitionKind.BuiltInCurrentRid)]
    [InlineData(OpenCodeRuntimeAcquisitionKind.ManagedWsl)]
    public async Task SelectedSidecarOmitsRetiredSharingActionsEvenAfterLegacyShareMetadata(
        OpenCodeRuntimeAcquisitionKind acquisitionKind)
    {
        var storage = CreateManagedWslEnvironmentStorageRoot();
        try
        {
            using var server = new MultiSessionOpenCodeServer();
            var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
            var managedWsl = acquisitionKind == OpenCodeRuntimeAcquisitionKind.ManagedWsl;
            var workspace = managedWsl ? "/home/operator/repo" : Path.GetTempPath();
            const string sessionId = "ses-retired-sharing";
            server.SetSessionInfo(sessionId, workspace);
            await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
            {
                WorkspacePath = managedWsl ? @"\\wsl.localhost\Ubuntu\home\operator\repo" : workspace,
                AcquisitionKind = acquisitionKind,
                ExecutionTarget = managedWsl
                    ? new OpenCodeRuntimeExecutionTarget(OpenCodeRuntimeTargetKind.WslDistro, "Ubuntu", workspace)
                    : null,
                ExistingSessionId = sessionId,
                CreateSessionOnStart = false,
            }, storage.StorageRoot);

            await session.InitializeAsync();

            Assert.Equal(1, leaseProvider.AcquireCount);
            Assert.Equal(
                new[] { OpenCodeRuntimeActionKind.Compact, OpenCodeRuntimeActionKind.Undo,
                    OpenCodeRuntimeActionKind.Redo, OpenCodeRuntimeActionKind.Fork },
                session.Capabilities.RuntimeActions.Select(action => action.Kind));

            server.PushGlobalEvent(workspace, "session.updated", new
            {
                sessionID = sessionId,
                info = new
                {
                    id = sessionId,
                    directory = workspace,
                    title = "Legacy shared session",
                    share = new { url = "https://share.example.test/legacy" },
                },
            });
            await WaitUntilAsync(() => session.Title == "Legacy shared session", TimeSpan.FromSeconds(3));

            foreach (var action in new[] { OpenCodeRuntimeActionKind.Share, OpenCodeRuntimeActionKind.Unshare })
            {
                Assert.DoesNotContain(session.Capabilities.RuntimeActions, option => option.Kind == action);
                await Assert.ThrowsAsync<NotSupportedException>(() => session.ExecuteRuntimeActionAsync(action));
            }
        }
        finally
        {
            Directory.Delete(storage.EnvironmentRoot, recursive: true);
        }
    }
}
