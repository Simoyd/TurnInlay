using OpenCodeAvalonia.Core;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.LiveSmoke;

internal sealed class LiveSmokeDedicatedSidecarLeaseProvider(
    Uri endpoint,
    OpenCodeSidecarConnectionCredentials credentials,
    OpenCodeRuntimeDiagnosticSidecarProvenance provenance,
    Func<bool> isRunning) : IOpenCodeSidecarLeaseProvider
{
    private int _acquired;

    public Task<OpenCodeSidecarLease> AcquireAsync(
        OpenCodeSidecarLeaseRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (request.AcquisitionKind != OpenCodeRuntimeAcquisitionKind.BuiltInCurrentRid
            || request.TargetKind != OpenCodeRuntimeTargetKind.CurrentProcess)
        {
            throw new InvalidOperationException("The Live Smoke dedicated sidecar lease supports only the built-in current-process target.");
        }

        if (Interlocked.Exchange(ref _acquired, 1) != 0)
        {
            throw new InvalidOperationException("The Live Smoke dedicated sidecar may be leased only once.");
        }

        if (!isRunning())
        {
            throw new InvalidOperationException("The Live Smoke dedicated sidecar exited before Runtime acquired its lease.");
        }

        return Task.FromResult(new OpenCodeSidecarLease(
            endpoint,
            static () => ValueTask.CompletedTask,
            credentials: credentials,
            provenance: provenance,
            isRunning: isRunning));
    }
}
