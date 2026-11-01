using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;

namespace OpenCodeAvalonia.Runtime.Tests;

// Test-only inspection of a suspended reader, starting at its fake transport read.
// No product hook, payload copy, or process-wide allocation assertion is needed.
internal static class SseReaderRetentionProbe
{
    internal static StringBuilder? FindBuilder(Task read, string method)
    {
        var pending = new Queue<object>();
        var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
        pending.Enqueue(read);
        while (pending.TryDequeue(out var current))
        {
            if (!seen.Add(current)) continue;
            if (current is Delegate callback)
            {
                if (callback.Target is { } target) pending.Enqueue(target);
                continue;
            }
            if (current is IList list)
            {
                foreach (var item in list) if (item is not null) pending.Enqueue(item);
                continue;
            }
            for (var type = current.GetType(); type is not null; type = type.BaseType)
            {
                foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (field.Name == "StateMachine" && field.GetValue(current) is { } machine
                        && machine.GetType().Name.Contains($"<{method}>", StringComparison.Ordinal))
                    {
                        return machine.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                            .Where(item => item.FieldType == typeof(StringBuilder))
                            .Select(item => (StringBuilder?)item.GetValue(machine)).Single();
                    }
                    if (field.Name is "m_continuationObject" or "m_action" or "_continuation" or "_action"
                        && field.GetValue(current) is { } continuation)
                        pending.Enqueue(continuation);
                }
            }
        }
        return null;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static WeakReference CaptureStorage(Task read, string method, int expectedLength)
    {
        var builder = FindBuilder(read, method);
        Assert.NotNull(builder);
        Assert.Equal(expectedLength, builder.Length);
        return new WeakReference(builder);
    }

    internal static async Task AssertCollectedAsync(WeakReference storage)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        while (storage.IsAlive)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            if (storage.IsAlive) await Task.Delay(10, timeout.Token);
        }
    }
}
