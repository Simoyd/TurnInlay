using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace OpenCodeAvalonia.DumpMcp;

public enum InspectionOperation
{
    Runtimes, RuntimeVersion, Modules, Threads, ManagedStacks, GcHeap, HeapStatistics,
    ObjectsByType, ObjectsByMethodTable, Object, Array, GcRoot, AsyncStateMachines,
    FinalizerQueue, GcHandles, MonitorLocks, Exception, Help
}

// Only fields relevant to the selected discriminator are accepted, including explicit false/null fields.
public sealed record InspectionArguments
{
    public uint? ThreadIndex { get; init; }
    public bool AllThreads { get; init; }
    public bool IncludeLocals { get; init; }
    public string? Address { get; init; }
    public string? MethodTable { get; init; }
    public string? TypeFilter { get; init; }
    public uint? Start { get; init; }
    public uint? Length { get; init; }
    public bool Details { get; init; }
    public bool NoFields { get; init; }
    public bool NoStacks { get; init; }
    public int? RootLimit { get; init; }
    public bool IncludeTasks { get; init; }
    public bool IncludeCompleted { get; init; }
    public bool Fields { get; init; }
    public bool Statistics { get; init; }
    public bool AllLocks { get; init; }
    public bool Nested { get; init; }
    public InspectionOperation? HelpOperation { get; init; }
}

public sealed record InspectionRecipe(string Identity, string[] Commands);

public static partial class Inspection
{
    // Command grammar audited against diagnostics ad724c4b85e7ae775e42f393c6e95a7557a57954:
    // ExtensionCommands/{DumpHeap,GCRoot,DumpAsync}Command.cs and SOS/Strike/{sos.def,sosdocs.txt}.
    // Export/option availability is not Windows runtime proof. dotnet-dump modules/lm means
    // native process modules, so CDB lm preserves that meaning (not managed assemblies).
    public static InspectionRecipe Create(InspectionOperation operation, JsonElement arguments)
    {
        if (!Enum.IsDefined(operation) || arguments.ValueKind != JsonValueKind.Object)
            throw new BoundaryException("invalid_operation_arguments");
        string[] allowed = operation switch
        {
            InspectionOperation.ManagedStacks => ["threadIndex", "allThreads", "includeLocals"],
            InspectionOperation.ObjectsByType => ["typeFilter"],
            InspectionOperation.ObjectsByMethodTable => ["methodTable"],
            InspectionOperation.Object => ["address", "noFields"],
            InspectionOperation.Array => ["address", "start", "length", "details", "noFields"],
            InspectionOperation.GcRoot => ["address", "noStacks", "rootLimit"],
            InspectionOperation.AsyncStateMachines => ["address", "methodTable", "typeFilter", "includeTasks", "includeCompleted", "fields", "statistics"],
            InspectionOperation.MonitorLocks => ["allLocks"],
            InspectionOperation.Exception => ["address", "nested", "threadIndex"],
            InspectionOperation.Help => ["helpOperation"],
            _ => []
        };
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in arguments.EnumerateObject())
            if (!allowed.Contains(property.Name, StringComparer.Ordinal) || !seen.Add(property.Name))
                throw new BoundaryException("unexpected_argument");
        InspectionArguments a;
        try { a = arguments.Deserialize<InspectionArguments>(JsonDefaults.Options)!; }
        catch (JsonException) { throw new BoundaryException("invalid_operation_arguments"); }
        if (a.ThreadIndex > int.MaxValue || (a.AllThreads && a.ThreadIndex.HasValue) || a.RootLimit <= 0 ||
            a.Length == 0 || (a.NoFields && operation == InspectionOperation.Array && !a.Details))
            throw new BoundaryException("invalid_operation_arguments");
        var command = operation switch
        {
            InspectionOperation.Runtimes => "runtimes",
            InspectionOperation.RuntimeVersion => "eeversion",
            InspectionOperation.Modules => "lm",
            InspectionOperation.Threads => "clrthreads",
            InspectionOperation.ManagedStacks => "clrstack" + Flag(a.AllThreads, "-all") + Flag(a.IncludeLocals, "-a"),
            InspectionOperation.GcHeap => "eeheap -gc",
            InspectionOperation.HeapStatistics => "dumpheap -stat",
            InspectionOperation.ObjectsByType => "dumpheap -type " + Type(a.TypeFilter),
            InspectionOperation.ObjectsByMethodTable => "dumpheap -mt " + Address(a.MethodTable),
            InspectionOperation.Object => "dumpobj" + Flag(a.NoFields, "-nofields") + " " + Address(a.Address),
            InspectionOperation.Array => "dumparray" + Number(a.Start, "-start") + Number(a.Length, "-length") + Flag(a.Details, "-details") + Flag(a.NoFields, "-nofields") + " " + Address(a.Address),
            InspectionOperation.GcRoot => "gcroot" + Flag(a.NoStacks, "-nostacks") + (a.RootLimit is { } limit ? " -limit " + limit.ToString(CultureInfo.InvariantCulture) : "") + " " + Address(a.Address),
            InspectionOperation.AsyncStateMachines => "dumpasync" + (a.Address is null ? "" : " --address " + Address(a.Address)) +
                (a.MethodTable is null ? "" : " --methodtable " + Address(a.MethodTable)) + (a.TypeFilter is null ? "" : " --type " + Type(a.TypeFilter)) +
                Flag(a.IncludeTasks, "--tasks") + Flag(a.IncludeCompleted, "--completed") + Flag(a.Fields, "--fields") + Flag(a.Statistics, "--stats"),
            InspectionOperation.FinalizerQueue => "finalizequeue",
            InspectionOperation.GcHandles => "gchandles",
            InspectionOperation.MonitorLocks => "syncblk" + Flag(a.AllLocks, "-all"),
            InspectionOperation.Exception => "printexception" + Flag(a.Nested, "-nested") + (a.Address is null ? "" : " " + Address(a.Address)),
            InspectionOperation.Help => "help " + Help(a.HelpOperation),
            _ => throw new BoundaryException("unsupported_operation")
        };
        if (operation == InspectionOperation.Help && a.HelpOperation == InspectionOperation.Modules)
            throw new BoundaryException("native_modules_help_not_available_use_documented_lm_mapping");
        if (operation != InspectionOperation.Modules) command = "!sos." + command;
        return new("inspection/" + operation, a.ThreadIndex is { } thread
            ? ["~" + thread.ToString(CultureInfo.InvariantCulture) + "s", command] : [command]);
    }

    private static string Flag(bool value, string option) => value ? " " + option : "";
    private static string Number(uint? value, string option) => value is { } n ? " " + option + " " + n.ToString(CultureInfo.InvariantCulture) : "";
    public static string Address(string? value)
    {
        if (value is null) throw new BoundaryException("address_required");
        var digits = value.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? value[2..] : value;
        if (digits.Length is < 1 or > 16 || !digits.All(char.IsAsciiHexDigit) ||
            !ulong.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var address) || address == 0)
            throw new BoundaryException("invalid_address");
        return "0x" + address.ToString("x", CultureInfo.InvariantCulture);
    }

    private static string Type(string? value)
    {
        // A deliberately restricted single-token substring needs no analyzer escaping. No quoting,
        // whitespace, option prefixes, shell metacharacters, or command separators are admitted.
        if (value is null || value.Length is < 1 or > 256 || !TypeToken().IsMatch(value))
            throw new BoundaryException("invalid_type_filter_use_method_table_for_other_names");
        return value;
    }

    [GeneratedRegex(@"\A[A-Za-z_][A-Za-z0-9_.+`\[\],<>]*\z", RegexOptions.CultureInvariant)]
    private static partial Regex TypeToken();

    private static string Help(InspectionOperation? operation) => operation switch
    {
        InspectionOperation.Runtimes => "runtimes", InspectionOperation.RuntimeVersion => "eeversion",
        InspectionOperation.Modules => "lm", InspectionOperation.Threads => "clrthreads",
        InspectionOperation.ManagedStacks => "clrstack", InspectionOperation.GcHeap => "eeheap",
        InspectionOperation.HeapStatistics or InspectionOperation.ObjectsByType or InspectionOperation.ObjectsByMethodTable => "dumpheap",
        InspectionOperation.Object => "dumpobj", InspectionOperation.Array => "dumparray", InspectionOperation.GcRoot => "gcroot",
        InspectionOperation.AsyncStateMachines => "dumpasync", InspectionOperation.FinalizerQueue => "finalizequeue",
        InspectionOperation.GcHandles => "gchandles", InspectionOperation.MonitorLocks => "syncblk", InspectionOperation.Exception => "printexception",
        _ => throw new BoundaryException("invalid_help_operation")
    };
}
