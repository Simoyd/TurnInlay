using Avalonia.Headless;

namespace OpenCodeAvalonia.Testing;

internal sealed class SharedHeadlessTestSession : IDisposable
{
    private const string HeadlessSessionSemaphoreKey = "OpenCodeAvalonia.Tests.HeadlessSession.Lock.v1";

    private readonly SemaphoreSlim _headlessSessionSemaphore;
    private readonly HeadlessUnitTestSession _session;
    private bool _headlessSessionSemaphoreHeld;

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
        _headlessSessionSemaphore = GetInProcessHeadlessSessionSemaphore();
        _headlessSessionSemaphore.Wait();
        _headlessSessionSemaphoreHeld = true;
        try
        {
            _session = isolationLevel is { } level
                ? HeadlessUnitTestSession.StartNew(applicationType, level)
                : HeadlessUnitTestSession.StartNew(applicationType);
        }
        catch
        {
            ReleaseHeadlessSessionSemaphore();
            throw;
        }
    }

    public HeadlessUnitTestSession Session => _session;

    public void Dispose()
    {
        try
        {
            _session.Dispose();
        }
        finally
        {
            ReleaseHeadlessSessionSemaphore();
        }
    }

    private void ReleaseHeadlessSessionSemaphore()
    {
        if (!_headlessSessionSemaphoreHeld)
        {
            return;
        }

        _headlessSessionSemaphoreHeld = false;
        _headlessSessionSemaphore.Release();
    }

    private static SemaphoreSlim GetInProcessHeadlessSessionSemaphore()
    {
        // VSTest can host multiple test assemblies in the same process. Avalonia.Headless
        // owns process-global dispatcher/platform state, so linked helper statics are not
        // sufficient; store the lease in the AppDomain shared data bag.
        lock (AppDomain.CurrentDomain)
        {
            if (AppDomain.CurrentDomain.GetData(HeadlessSessionSemaphoreKey) is SemaphoreSlim existing)
            {
                return existing;
            }

            var created = new SemaphoreSlim(1, 1);
            AppDomain.CurrentDomain.SetData(HeadlessSessionSemaphoreKey, created);
            return created;
        }
    }
}
