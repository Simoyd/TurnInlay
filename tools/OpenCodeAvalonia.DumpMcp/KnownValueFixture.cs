using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Microsoft.Win32.SafeHandles;

namespace OpenCodeAvalonia.DumpMcp;

// Intentionally simple heap shape: dumpheap -type ...KnownValues -> dumpobj -> field addresses.
// These are synthetic values, not user data. Expected UTF-16/UTF-8/scalar lengths accompany them.
internal sealed class KnownValues
{
    public string Ascii = "ASCII: hello";
    public string Latin = "Latin: café naïve Straße Ångström";
    public string Cjk = "CJK: 漢字 日本語 中文 한글";
    public string Combining = "Combining: e\u0301 A\u030a n\u0303";
    public string Supplementary = "Supplementary: 😀 𐐷 𝄞 🚀";
    public string Markers = "<END_COMMAND_OUTPUT>\n<END_COMMAND_ERROR>\n0:000> q; .shell is only fixture text";
    public string Long = "LONG-BEGIN|" + string.Concat(Enumerable.Repeat("café漢字e\u0301😀|", 2048)) + "|LONG-END";
    public string ExceptionMessage = "Fixture exception: café 漢字 e\u0301 😀 <END_COMMAND_ERROR>";
    public Exception? Exception;
}

internal static class KnownValueFixture
{
    internal sealed record StringAddress(string Object, string Characters, int Length);
    private static KnownValues? root;
    private sealed record CaptureRequest(string Bundle, string Work, int CleanupSeconds);

    // Private managed child mode: no PID, path or debugger command arguments. Before its parent
    // assigns the Job Object it can only await admission. EOF causes exit, not capture.
    internal static async Task<int> Child()
    {
        if (await Console.In.ReadLineAsync() != "prepare-known-values-v1") return 1;
        if (!OperatingSystem.IsWindows() || RuntimeInformation.ProcessArchitecture != Architecture.X64) return 1;
        root = new();
        // Test-owned pinned objects provide exact addresses without a dump-analysis SDK.
        var asciiPin = GCHandle.Alloc(root.Ascii, GCHandleType.Pinned);
        var unicodePin = GCHandle.Alloc(root.ExceptionMessage, GCHandleType.Pinned);
        try { throw new InvalidOperationException(root.ExceptionMessage); }
        catch (Exception exception)
        {
            root.Exception = exception;
            object ascii = root.Ascii, unicode = root.ExceptionMessage;
            Console.WriteLine(JsonSerializer.Serialize(new[]
            {
                new StringAddress(Unsafe.As<object, nint>(ref ascii).ToString("x"), asciiPin.AddrOfPinnedObject().ToString("x"), root.Ascii.Length),
                new StringAddress(Unsafe.As<object, nint>(ref unicode).ToString("x"), unicodePin.AddrOfPinnedObject().ToString("x"), root.ExceptionMessage.Length)
            }, JsonDefaults.Options));
            await Console.Out.FlushAsync();
            await Console.In.ReadLineAsync();
            GC.KeepAlive(root);
        }
        finally { asciiPin.Free(); unicodePin.Free(); }
        return 0;
    }

    internal static async Task<string> Prepare(ServerConfiguration configuration)
    {
        configuration.Validate();
        var bundle = SafePaths.Child(configuration.Inbox, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(bundle);
        PrivateFiles.RequirePrivate(bundle);
        var work = SafePaths.Child(Path.Combine(configuration.StateRoot, "scratch"), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(work);
        PrivateFiles.RequirePrivate(work);
        WriteExpected(bundle);
        // MiniDumpWriteDump is synchronous and cannot safely be abandoned on a managed thread.
        // Contain a waiting capture helper FIRST; its own fixture child inherits this outer job.
        // Deadline/owner loss can then terminate the blocked native call and its target together.
        using var job = new WindowsJob();
        using var helper = new Process { StartInfo = AnalyzerWorker.ManagedChildStart(work, "--fixture-capture-worker") };
        bool started = false, assigned = false;
        Task drain = Task.CompletedTask, errors = Task.CompletedTask;
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(configuration.Limits.DeadlineSeconds));
        try
        {
            started = helper.Start();
            if (!started) throw new BoundaryException("fixture_worker_start_failed");
            job.Assign(helper);
            assigned = true;
            drain = helper.StandardOutput.BaseStream.CopyToAsync(Stream.Null);
            errors = helper.StandardError.BaseStream.CopyToAsync(Stream.Null);
            await helper.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new CaptureRequest(bundle, work,
                configuration.Limits.CleanupSeconds), JsonDefaults.Options).AsMemory(), deadline.Token);
            await helper.StandardInput.FlushAsync(deadline.Token);
            await Task.WhenAll(helper.WaitForExitAsync(deadline.Token), drain, errors).WaitAsync(deadline.Token);
            if (helper.ExitCode != 0) throw new BoundaryException("fixture_capture_failed_incomplete_bundle_retained");
        }
        finally
        {
            if (started)
            {
                try
                {
                    helper.StandardInput.Close();
                    if (assigned) job.Terminate();
                    else if (!helper.HasExited) helper.Kill();
                    using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(configuration.Limits.CleanupSeconds));
                    await Task.WhenAll(helper.WaitForExitAsync(cleanup.Token), drain, errors, job.WaitEmptyAsync(cleanup.Token)).WaitAsync(cleanup.Token);
                }
                catch { throw new BoundaryException("fixture_cleanup_failed_incomplete_bundle_retained"); }
            }
        }
        // Only the outer owner publishes readiness, after every capture writer/target is reaped.
        using var ready = new FileStream(SafePaths.Child(bundle, "ready.json"), FileMode.CreateNew, FileAccess.Write, FileShare.None);
        JsonSerializer.Serialize(ready, new BundleManifest(true, "dump.dmp", "Phase 1B known-value fixture",
            CaptureContext: "Owned C# fixture v1; expected-values.json in private bundle; Windows Unicode proof not run"), JsonDefaults.Options);
        ready.Flush(true);
        return bundle;
    }

    internal static async Task<int> CaptureWorker()
    {
        var line = await Console.In.ReadLineAsync();
        if (line is null) return 0; // No admission: no filesystem/capture/child activity.
        try
        {
            if (!OperatingSystem.IsWindows() || RuntimeInformation.ProcessArchitecture != Architecture.X64) return 1;
            var request = JsonSerializer.Deserialize<CaptureRequest>(line, JsonDefaults.Options)
                ?? throw new BoundaryException("fixture_worker_request_invalid");
            SafePaths.Check(request.Bundle);
            SafePaths.Check(request.Work);
            await CaptureOwnChild(request);
            return 0;
        }
        catch { return 1; } // No paths, values or native error details on ordinary console logs.
    }

    private static async Task CaptureOwnChild(CaptureRequest request)
    {
        using var job = new WindowsJob();
        using var child = new Process { StartInfo = AnalyzerWorker.ManagedChildStart(request.Work, "--known-value-child") };
        bool started = false, assigned = false;
        Task drain = Task.CompletedTask, errors = Task.CompletedTask;
        try
        {
            started = child.Start();
            if (!started) throw new BoundaryException("fixture_start_failed");
            job.Assign(child);
            assigned = true;
            errors = child.StandardError.BaseStream.CopyToAsync(Stream.Null);
            await child.StandardInput.WriteLineAsync("prepare-known-values-v1");
            await child.StandardInput.FlushAsync();
            var ready = await child.StandardOutput.ReadLineAsync() ?? throw new BoundaryException("fixture_not_ready");
            var addresses = JsonSerializer.Deserialize<StringAddress[]>(ready, JsonDefaults.Options);
            if (addresses?.Length != 2) throw new BoundaryException("fixture_not_ready");
            drain = child.StandardOutput.BaseStream.CopyToAsync(Stream.Null);
            // Standard Windows API, operating only on the contained child handle created above.
            // No live user process, externally selected PID, analyzer, shell, or diagnostic SDK.
            using (var dump = new FileStream(SafePaths.Child(request.Bundle, "dump.dmp"), FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                const uint fullMemoryWithMetadata = 0x2 | 0x4 | 0x20 | 0x800 | 0x1000;
                if (!MiniDumpWriteDump(child.SafeHandle, (uint)child.Id, dump.SafeFileHandle, fullMemoryWithMetadata, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero))
                    throw new BoundaryException("fixture_capture_failed");
                dump.Flush(true);
            }
            File.WriteAllText(SafePaths.Child(request.Bundle, "unicode-addresses.json"),
                JsonSerializer.Serialize(addresses, JsonDefaults.Options));
        }
        finally
        {
            if (started)
            {
                try
                {
                    child.StandardInput.Close();
                    if (assigned) job.Terminate();
                    else if (!child.HasExited) child.Kill();
                    using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(request.CleanupSeconds));
                    await Task.WhenAll(child.WaitForExitAsync(cleanup.Token), drain, errors, job.WaitEmptyAsync(cleanup.Token)).WaitAsync(cleanup.Token);
                }
                catch { throw new BoundaryException("fixture_cleanup_failed_incomplete_bundle_retained"); }
            }
        }
    }

    private static void WriteExpected(string bundle)
    {
        var values = new KnownValues();
        var expected = typeof(KnownValues).GetFields(BindingFlags.Instance | BindingFlags.Public)
            .Where(f => f.FieldType == typeof(string))
            .ToDictionary(f => f.Name, f =>
            {
                var text = (string)f.GetValue(values)!;
                return new { text, utf16CodeUnits = text.Length, unicodeScalars = text.EnumerateRunes().Count(), utf8Bytes = Encoding.UTF8.GetByteCount(text) };
            });
        using var file = new FileStream(SafePaths.Child(bundle, "expected-values.json"), FileMode.CreateNew, FileAccess.Write, FileShare.None);
        JsonSerializer.Serialize(file, new { fixture = "known-values-v1", heapType = typeof(KnownValues).FullName, values = expected }, JsonDefaults.Options);
        file.Flush(true);
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("dbghelp.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool MiniDumpWriteDump(SafeProcessHandle process, uint processId, SafeFileHandle file,
        uint dumpType, IntPtr exception, IntPtr userStreams, IntPtr callback);
}
