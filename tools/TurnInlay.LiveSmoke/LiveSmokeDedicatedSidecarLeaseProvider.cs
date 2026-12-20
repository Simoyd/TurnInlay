using TurnInlay.Core;
using TurnInlay.Runtime;

namespace TurnInlay.LiveSmoke;

internal sealed class LiveSmokeDedicatedSidecarLeaseProvider(
    Uri endpoint,
    TurnInlaySidecarConnectionCredentials credentials,
    TurnInlayRuntimeDiagnosticSidecarProvenance provenance,
    Func<bool> isRunning) : ITurnInlaySidecarLeaseProvider
{
    private int _acquired;

    public Task<TurnInlaySidecarLease> AcquireAsync(
        TurnInlaySidecarLeaseRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (request.AcquisitionKind != TurnInlayRuntimeAcquisitionKind.BuiltInCurrentRid
            || request.TargetKind != TurnInlayRuntimeTargetKind.CurrentProcess)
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

        return Task.FromResult(new TurnInlaySidecarLease(
            endpoint,
            static () => ValueTask.CompletedTask,
            credentials: credentials,
            provenance: provenance,
            isRunning: isRunning));
    }
}
