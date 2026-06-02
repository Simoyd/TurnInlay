using Avalonia.Headless;

namespace OpenCodeAvalonia.Testing;

internal sealed class SharedHeadlessTestSession : IDisposable
{
    private readonly HeadlessUnitTestSession _session;

    public SharedHeadlessTestSession(Type applicationType)
        : this(applicationType, isolationLevel: null)
    {
    }

    public SharedHeadlessTestSession(Type applicationType, AvaloniaTestIsolationLevel isolationLevel)
        : this(applicationType, (AvaloniaTestIsolationLevel?)isolationLevel)
    {
    }

    private SharedHeadlessTestSession(Type applicationType, AvaloniaTestIsolationLevel? isolationLevel)
    {
        _session = isolationLevel is { } level
            ? HeadlessUnitTestSession.StartNew(applicationType, level)
            : HeadlessUnitTestSession.StartNew(applicationType);
    }

    public HeadlessUnitTestSession Session => _session;

    public void Dispose()
    {
        _session.Dispose();
    }
}
