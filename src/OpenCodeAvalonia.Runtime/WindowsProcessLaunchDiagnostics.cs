using System.Globalization;
using System.Runtime.InteropServices;

namespace OpenCodeAvalonia.Runtime;

internal sealed record WindowsProcessLaunchDiagnostics
{
    internal enum HandleType
    {
        Unknown,
        Disk,
        Character,
        Pipe,
        Remote,
    }

    internal readonly record struct HandleSnapshot(
        bool IsValid,
        bool? IsInheritable,
        HandleType Type,
        int? InspectionError);

    private string ApplicationSource { get; init; } = string.Empty;
    private string ApplicationKind { get; init; } = string.Empty;
    private int ApplicationLength { get; init; }
    private string ApplicationSuffix { get; init; } = string.Empty;
    private int ArgumentCount { get; init; }
    private int CommandLineLength { get; init; }
    private string CurrentDirectoryKind { get; init; } = string.Empty;
    private int CurrentDirectoryLength { get; init; }
    private bool CurrentDirectoryExists { get; init; }
    private bool InheritHandles { get; init; }
    private uint CreationFlags { get; init; }
    private int StartupInfoSize { get; init; }
    private int ExpectedStartupInfoSize { get; init; }
    private int StartupFlags { get; init; }
    private bool AttributeListPresent { get; init; }
    private int HandleListCount { get; init; }
    private int HandleListBytes { get; init; }
    private HandleSnapshot StandardInput { get; init; }
    private HandleSnapshot StandardOutput { get; init; }
    private HandleSnapshot StandardError { get; init; }
    private int EnvironmentEntries { get; init; }
    private int EnvironmentBytes { get; init; }
    private bool EnvironmentDoubleNull { get; init; }
    private Architecture ProcessArchitecture { get; init; }
    private Version OsVersion { get; init; } = new(0, 0);

    internal static WindowsProcessLaunchDiagnostics Create(
        bool verifiedLaunchTicket,
        string applicationName,
        int argumentCount,
        int commandLineLength,
        string? currentDirectory,
        bool currentDirectoryExists,
        bool inheritHandles,
        uint creationFlags,
        int startupInfoSize,
        int expectedStartupInfoSize,
        int startupFlags,
        bool attributeListPresent,
        int handleListCount,
        int handleListBytes,
        HandleSnapshot standardInput,
        HandleSnapshot standardOutput,
        HandleSnapshot standardError,
        int environmentEntries,
        int environmentBytes,
        bool environmentDoubleNull,
        Architecture processArchitecture,
        Version osVersion)
    {
        return new WindowsProcessLaunchDiagnostics
        {
            ApplicationSource = verifiedLaunchTicket ? "verified-ticket" : "ordinary-path",
            ApplicationKind = ClassifyPath(applicationName),
            ApplicationLength = applicationName.Length,
            ApplicationSuffix = CreateSafeExecutableSuffix(applicationName),
            ArgumentCount = argumentCount,
            CommandLineLength = commandLineLength,
            CurrentDirectoryKind = ClassifyPath(currentDirectory),
            CurrentDirectoryLength = currentDirectory?.Length ?? 0,
            CurrentDirectoryExists = currentDirectoryExists,
            InheritHandles = inheritHandles,
            CreationFlags = creationFlags,
            StartupInfoSize = startupInfoSize,
            ExpectedStartupInfoSize = expectedStartupInfoSize,
            StartupFlags = startupFlags,
            AttributeListPresent = attributeListPresent,
            HandleListCount = handleListCount,
            HandleListBytes = handleListBytes,
            StandardInput = standardInput,
            StandardOutput = standardOutput,
            StandardError = standardError,
            EnvironmentEntries = environmentEntries,
            EnvironmentBytes = environmentBytes,
            EnvironmentDoubleNull = environmentDoubleNull,
            ProcessArchitecture = processArchitecture,
            OsVersion = osVersion,
        };
    }

    internal string Format(int nativeError)
    {
        return string.Concat(
            FormattableString.Invariant($"CreateProcess diagnostics: applicationSource={ApplicationSource}; applicationKind={ApplicationKind}; applicationLength={ApplicationLength}; applicationSuffix={ApplicationSuffix}; "),
            FormattableString.Invariant($"argumentCount={ArgumentCount}; commandLineLength={CommandLineLength}; currentDirectoryKind={CurrentDirectoryKind}; currentDirectoryLength={CurrentDirectoryLength}; currentDirectoryExists={FormatBoolean(CurrentDirectoryExists)}; "),
            FormattableString.Invariant($"inheritHandles={FormatBoolean(InheritHandles)}; creationFlags=0x{CreationFlags:X8}; startupInfoSize={StartupInfoSize}; expectedStartupInfoSize={ExpectedStartupInfoSize}; startupFlags=0x{StartupFlags:X8}; "),
            FormattableString.Invariant($"attributeListPresent={FormatBoolean(AttributeListPresent)}; handleListCount={HandleListCount}; handleListBytes={HandleListBytes}; stdin={FormatHandle(StandardInput)}; stdout={FormatHandle(StandardOutput)}; stderr={FormatHandle(StandardError)}; "),
            FormattableString.Invariant($"environmentEntries={EnvironmentEntries}; environmentBytes={EnvironmentBytes}; environmentDoubleNull={FormatBoolean(EnvironmentDoubleNull)}; processArchitecture={ProcessArchitecture.ToString().ToLowerInvariant()}; osBuild={OsVersion}; nativeError={nativeError}."));
    }

    internal static string ClassifyPath(string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return "none";
        }

        const string extendedPrefix = @"\\?\";
        const string volumePrefix = @"\\?\Volume{";
        if (path.StartsWith(volumePrefix, StringComparison.OrdinalIgnoreCase))
        {
            var closingBrace = path.IndexOf('}', volumePrefix.Length);
            var guidStart = volumePrefix.Length;
            return closingBrace > guidStart
                   && closingBrace + 1 < path.Length
                   && IsDirectorySeparator(path[closingBrace + 1])
                   && Guid.TryParse(path.AsSpan(guidStart, closingBrace - guidStart), out _)
                ? "volume-guid"
                : "other";
        }

        if (path.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase))
        {
            return "unc";
        }

        if (path.StartsWith(extendedPrefix, StringComparison.Ordinal))
        {
            return path.Length >= 7
                   && IsAsciiLetter(path[4])
                   && path[5] == ':'
                   && IsDirectorySeparator(path[6])
                ? "extended-drive"
                : "other";
        }

        if (path.Length >= 3
            && IsAsciiLetter(path[0])
            && path[1] == ':'
            && IsDirectorySeparator(path[2]))
        {
            return "drive-letter";
        }

        return path.StartsWith(@"\\", StringComparison.Ordinal) ? "unc" : "other";
    }

    private static string CreateSafeExecutableSuffix(string applicationName)
    {
        var end = applicationName.Length;
        while (end > 0 && IsDirectorySeparator(applicationName[end - 1]))
        {
            end--;
        }

        var start = end;
        while (start > 0 && !IsDirectorySeparator(applicationName[start - 1]))
        {
            start--;
        }

        var suffix = applicationName[start..end];
        return suffix.Length is > 0 and <= 64 && suffix.All(IsSafeSuffixCharacter)
            ? suffix
            : "omitted";
    }

    private static string FormatHandle(HandleSnapshot handle)
    {
        var inheritable = handle.IsInheritable switch
        {
            true => "true",
            false => "false",
            null => "unknown",
        };
        var inspectionError = handle.InspectionError?.ToString(CultureInfo.InvariantCulture) ?? "none";
        return $"{{valid={FormatBoolean(handle.IsValid)},inherit={inheritable},type={FormatHandleType(handle.Type)},inspectionError={inspectionError}}}";
    }

    private static string FormatHandleType(HandleType type)
    {
        return type switch
        {
            HandleType.Disk => "disk",
            HandleType.Character => "character",
            HandleType.Pipe => "pipe",
            HandleType.Remote => "remote",
            _ => "unknown",
        };
    }

    private static string FormatBoolean(bool value) => value ? "true" : "false";

    private static bool IsAsciiLetter(char character)
    {
        return character is >= 'A' and <= 'Z' or >= 'a' and <= 'z';
    }

    private static bool IsDirectorySeparator(char character) => character is '\\' or '/';

    private static bool IsSafeSuffixCharacter(char character)
    {
        return IsAsciiLetter(character)
               || character is >= '0' and <= '9'
               || character is '.' or '-' or '_';
    }
}
