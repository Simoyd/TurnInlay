using Avalonia.Headless;

namespace OpenCodeAvalonia.Testing;

internal sealed class SharedHeadlessTestSession : IDisposable
{
    private readonly HeadlessUnitTestSession _session;

    public SharedHeadlessTestSession(Type applicationType)
    {
        _session = HeadlessUnitTestSession.StartNew(applicationType);
    }

    public HeadlessUnitTestSession Session => _session;

    public void Dispose()
    {
        _session.Dispose();
    }
}
