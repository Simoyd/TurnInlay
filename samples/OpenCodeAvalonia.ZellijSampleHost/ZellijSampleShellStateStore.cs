using System.Text.Json;

namespace OpenCodeAvalonia.ZellijSampleHost;

internal static class ZellijSampleShellStateStore
{
    private static readonly JsonSerializerOptions ShellStateJsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    private static readonly HashSet<string> ReservedDefaultStateBackupDirectories = new(StringComparer.OrdinalIgnoreCase)
    {
        "corruption",
        "reset",
    };

    public static ZellijSampleShellStateStartupResult PrepareStartup(ZellijSampleHostSettings settings)
    {
        if (!string.IsNullOrWhiteSpace(settings.StartupErrorMessage))
        {
            return ZellijSampleShellStateStartupResult.FatalResult(
                "Zellij SampleHost startup failed",
                settings.StartupErrorMessage);
        }

        if (!settings.ShellStateEnabled || string.IsNullOrWhiteSpace(settings.ShellStatePath))
        {
            return ZellijSampleShellStateStartupResult.Fresh(SuppressSave: true);
        }

        var shellStatePath = Path.GetFullPath(settings.ShellStatePath);
        if (settings.IsDefaultShellStatePath && !TryEnsureStateRoot(shellStatePath, out var stateRootError))
        {
            return ZellijSampleShellStateStartupResult.FatalResult(
                "Zellij SampleHost shell state startup failed",
                $"Default shell-state directory could not be created or validated. Shell state was not loaded or overwritten. {stateRootError}");
        }

        if (settings.ResetShellState)
        {
            return TryMoveExistingState(settings, shellStatePath, "reset", "reset shell state", out var resetBackupPath, out var resetError)
                ? ZellijSampleShellStateStartupResult.Fresh(
                    NoticeTitle: resetBackupPath is null ? null : "Zellij SampleHost shell state reset",
                    NoticeMessage: resetBackupPath is null ? null : $"Previous shell state was moved to '{resetBackupPath}'. A clean shell state was started.")
                : ZellijSampleShellStateStartupResult.FatalResult(
                    "Zellij SampleHost shell state reset failed",
                    $"Shell state could not be moved safely before reset. The previous state was not overwritten. {resetError}");
        }

        if (!File.Exists(shellStatePath))
        {
            return ZellijSampleShellStateStartupResult.Fresh();
        }

        if (!settings.RecoverShellState)
        {
            return ZellijSampleShellStateStartupResult.Fresh(SuppressSave: true);
        }

        try
        {
            var json = File.ReadAllText(shellStatePath);
            var state = DeserializeShellState(json);
            if (IsValidShellState(state))
            {
                return ZellijSampleShellStateStartupResult.Restored(state!);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            return TryQuarantineInvalidState(settings, shellStatePath, ex.Message);
        }

        return TryQuarantineInvalidState(settings, shellStatePath, "The persisted shell state is invalid or incompatible.");
    }

    public static void Save(string filePath, ZellijSampleShellState state)
    {
        var targetPath = Path.GetFullPath(filePath);
        var directory = Path.GetDirectoryName(targetPath);
        if (string.IsNullOrWhiteSpace(directory))
        {
            throw new IOException("Shell-state path must include a directory.");
        }

        Directory.CreateDirectory(directory);
        var tempPath = Path.Combine(directory, $".{Path.GetFileName(targetPath)}.{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(tempPath, JsonSerializer.Serialize(state, ShellStateJsonOptions));
            if (File.Exists(targetPath))
            {
                File.Replace(tempPath, targetPath, null);
            }
            else
            {
                File.Move(tempPath, targetPath, overwrite: false);
            }
        }
        finally
        {
            TryDeleteTempFile(tempPath);
        }
    }

    internal static bool IsValidShellState(ZellijSampleShellState? state)
    {
        if (state is null
            || state.SchemaVersion != ZellijSampleShellState.CurrentSchemaVersion
            || state.Tabs is null
            || state.Tabs.Count == 0
            || string.IsNullOrWhiteSpace(state.ActiveTabId))
        {
            return false;
        }

        var tabIds = new HashSet<string>(StringComparer.Ordinal);
        var paneIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var tab in state.Tabs)
        {
            if (string.IsNullOrWhiteSpace(tab.Id)
                || string.IsNullOrWhiteSpace(tab.Title)
                || string.IsNullOrWhiteSpace(tab.WorkspacePath)
                || tab.SelectedStackedPaneIds is null
                || tab.Panes is null
                || tab.Panes.Count == 0
                || !tabIds.Add(tab.Id))
            {
                return false;
            }

            var tabPaneIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var pane in tab.Panes)
            {
                if (string.IsNullOrWhiteSpace(pane.Id)
                    || string.IsNullOrWhiteSpace(pane.Title)
                    || !paneIds.Add(pane.Id)
                    || !tabPaneIds.Add(pane.Id))
                {
                    return false;
                }
            }

            foreach (var selection in tab.SelectedStackedPaneIds)
            {
                if (string.IsNullOrWhiteSpace(selection.Key)
                    || string.IsNullOrWhiteSpace(selection.Value)
                    || !tabPaneIds.Contains(selection.Value))
                {
                    return false;
                }
            }
        }

        return tabIds.Contains(state.ActiveTabId);
    }

    private static ZellijSampleShellState? DeserializeShellState(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object
            || !TryReadInt32(root, "schemaVersion", out var schemaVersion)
            || !TryReadString(root, "activeTabId", out var activeTabId)
            || !TryReadBoolean(root, "workspaceHeadersOnLeft", out var workspaceHeadersOnLeft)
            || !TryReadInt32(root, "nextWorkspaceOrdinal", out var nextWorkspaceOrdinal)
            || !root.TryGetProperty("tabs", out var tabsElement)
            || tabsElement.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var tabs = new List<ZellijSampleShellTabState>();
        foreach (var tabElement in tabsElement.EnumerateArray())
        {
            if (tabElement.ValueKind != JsonValueKind.Object
                || !TryReadString(tabElement, "id", out var id)
                || !TryReadString(tabElement, "title", out var title)
                || !TryReadString(tabElement, "workspacePath", out var workspacePath)
                || !TryReadInt32(tabElement, "nextPaneOrdinal", out var nextPaneOrdinal)
                || !TryReadSelectedStackedPaneIds(tabElement, out var selectedStackedPaneIds)
                || !TryReadPanes(tabElement, out var panes))
            {
                return null;
            }

            tabs.Add(new ZellijSampleShellTabState(
                id,
                title,
                workspacePath,
                TryReadOptionalString(tabElement, "selectedLayoutName"),
                nextPaneOrdinal,
                selectedStackedPaneIds,
                panes,
                ReadModelDefault(tabElement),
                ReadOptionalBoolean(tabElement, "modelDefaultCleared")));
        }

        return new ZellijSampleShellState(
            schemaVersion,
            activeTabId,
            workspaceHeadersOnLeft,
            nextWorkspaceOrdinal,
            tabs);
    }

    private static bool TryReadPanes(JsonElement tabElement, out IReadOnlyList<ZellijSampleShellPaneState> panes)
    {
        panes = Array.Empty<ZellijSampleShellPaneState>();
        if (!tabElement.TryGetProperty("panes", out var panesElement) || panesElement.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        var results = new List<ZellijSampleShellPaneState>();
        foreach (var paneElement in panesElement.EnumerateArray())
        {
            if (paneElement.ValueKind != JsonValueKind.Object
                || !TryReadString(paneElement, "id", out var id)
                || !TryReadString(paneElement, "title", out var title))
            {
                return false;
            }

            results.Add(new ZellijSampleShellPaneState(
                id,
                title,
                TryReadOptionalString(paneElement, "workspaceOverride"),
                TryReadOptionalString(paneElement, "existingSessionId"),
                ReadModelDefault(paneElement),
                ReadOptionalBoolean(paneElement, "modelDefaultCleared"),
                ReadSessionRunTarget(paneElement)));
        }

        panes = results;
        return true;
    }

    private static bool TryReadSelectedStackedPaneIds(JsonElement tabElement, out IReadOnlyDictionary<string, string> selectedStackedPaneIds)
    {
        selectedStackedPaneIds = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!tabElement.TryGetProperty("selectedStackedPaneIds", out var selectionsElement)
            || selectionsElement.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        var results = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var selection in selectionsElement.EnumerateObject())
        {
            if (selection.Value.ValueKind != JsonValueKind.String)
            {
                return false;
            }

            results[selection.Name] = selection.Value.GetString() ?? string.Empty;
        }

        selectedStackedPaneIds = results;
        return true;
    }

    private static ZellijSampleModelDefaultState? ReadModelDefault(JsonElement element)
    {
        if (!element.TryGetProperty("modelDefault", out var defaultElement)
            || defaultElement.ValueKind != JsonValueKind.Object
            || !TryReadString(defaultElement, "providerId", out var providerId)
            || !TryReadString(defaultElement, "modelId", out var modelId))
        {
            return null;
        }

        providerId = providerId.Trim();
        modelId = modelId.Trim();
        if (providerId.Length == 0 || modelId.Length == 0)
        {
            return null;
        }

        return new ZellijSampleModelDefaultState(
            providerId,
            modelId,
            NormalizeOptionalString(TryReadOptionalString(defaultElement, "variant")),
            NormalizeOptionalString(TryReadOptionalString(defaultElement, "preferredAgent")));
    }

    private static ZellijSampleRunTargetState? ReadSessionRunTarget(JsonElement element)
    {
        if (!element.TryGetProperty("sessionRunTarget", out var targetElement)
            || targetElement.ValueKind != JsonValueKind.Object
            || !TryReadString(targetElement, "providerId", out var providerId)
            || !TryReadString(targetElement, "modelId", out var modelId))
        {
            return null;
        }

        providerId = providerId.Trim();
        modelId = modelId.Trim();
        if (providerId.Length == 0 || modelId.Length == 0)
        {
            return null;
        }

        return new ZellijSampleRunTargetState(
            providerId,
            modelId,
            NormalizeOptionalString(TryReadOptionalString(targetElement, "variant")),
            NormalizeOptionalString(TryReadOptionalString(targetElement, "agent")));
    }

    private static bool TryReadString(JsonElement element, string propertyName, out string value)
    {
        value = string.Empty;
        if (!element.TryGetProperty(propertyName, out var property) || property.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        value = property.GetString() ?? string.Empty;
        return true;
    }

    private static string? TryReadOptionalString(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var property)
            || property.ValueKind == JsonValueKind.Null
            || property.ValueKind == JsonValueKind.Undefined)
        {
            return null;
        }

        return property.ValueKind == JsonValueKind.String ? property.GetString() : null;
    }

    private static bool TryReadBoolean(JsonElement element, string propertyName, out bool value)
    {
        value = false;
        if (!element.TryGetProperty(propertyName, out var property)
            || property.ValueKind is not JsonValueKind.True and not JsonValueKind.False)
        {
            return false;
        }

        value = property.GetBoolean();
        return true;
    }

    private static bool ReadOptionalBoolean(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out var property)
            && property.ValueKind is JsonValueKind.True or JsonValueKind.False
            && property.GetBoolean();
    }

    private static bool TryReadInt32(JsonElement element, string propertyName, out int value)
    {
        value = 0;
        return element.TryGetProperty(propertyName, out var property)
            && property.ValueKind == JsonValueKind.Number
            && property.TryGetInt32(out value);
    }

    private static string? NormalizeOptionalString(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static bool TryEnsureStateRoot(string shellStatePath, out string? error)
    {
        error = null;
        try
        {
            var stateRoot = Path.GetDirectoryName(shellStatePath);
            if (string.IsNullOrWhiteSpace(stateRoot))
            {
                error = "Shell-state path must include a directory.";
                return false;
            }

            Directory.CreateDirectory(stateRoot);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            error = ex.Message;
            return false;
        }
    }

    private static ZellijSampleShellStateStartupResult TryQuarantineInvalidState(ZellijSampleHostSettings settings, string shellStatePath, string reason)
    {
        return TryMoveExistingState(settings, shellStatePath, "corruption", "quarantine shell state", out var backupPath, out var error)
            ? ZellijSampleShellStateStartupResult.Fresh(
                NoticeTitle: "Zellij SampleHost shell state was corrupt",
                NoticeMessage: $"Previous shell state was invalid or corrupt and was moved to '{backupPath}'. A clean shell state was started. {reason}")
            : ZellijSampleShellStateStartupResult.FatalResult(
                "Zellij SampleHost shell state recovery failed",
                $"Shell state is invalid or corrupt and could not be moved safely. The previous state was not overwritten. {error}");
    }

    private static bool TryMoveExistingState(
        ZellijSampleHostSettings settings,
        string shellStatePath,
        string backupKind,
        string operation,
        out string? backupPath,
        out string? error)
    {
        backupPath = null;
        error = null;
        try
        {
            backupPath = settings.IsDefaultShellStatePath
                ? MoveDefaultStateEntries(shellStatePath, backupKind)
                : MoveCustomStateFile(shellStatePath, backupKind);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            error = $"Failed to {operation}: {ex.Message}";
            return false;
        }
    }

    private static string? MoveDefaultStateEntries(string shellStatePath, string backupKind)
    {
        var stateRoot = Path.GetDirectoryName(Path.GetFullPath(shellStatePath));
        if (string.IsNullOrWhiteSpace(stateRoot) || !Directory.Exists(stateRoot))
        {
            return null;
        }

        var entries = Directory.EnumerateFileSystemEntries(stateRoot)
            .Where(entry => !ReservedDefaultStateBackupDirectories.Contains(Path.GetFileName(entry)))
            .ToArray();
        if (entries.Length == 0)
        {
            return null;
        }

        var backupRoot = CreateUniqueBackupDirectory(stateRoot, backupKind);
        foreach (var entry in entries)
        {
            var destination = Path.Combine(backupRoot, Path.GetFileName(entry));
            if (File.Exists(entry))
            {
                File.Move(entry, destination, overwrite: false);
            }
            else
            {
                Directory.Move(entry, destination);
            }
        }

        return backupRoot;
    }

    private static string? MoveCustomStateFile(string shellStatePath, string backupKind)
    {
        if (!File.Exists(shellStatePath))
        {
            return null;
        }

        var directory = Path.GetDirectoryName(shellStatePath);
        if (string.IsNullOrWhiteSpace(directory))
        {
            throw new IOException("Shell-state path must include a directory.");
        }

        var backupRoot = CreateUniqueBackupDirectory(directory, backupKind);
        File.Move(shellStatePath, Path.Combine(backupRoot, Path.GetFileName(shellStatePath)), overwrite: false);
        return backupRoot;
    }

    private static string CreateUniqueBackupDirectory(string parentDirectory, string backupKind)
    {
        var backupParent = Path.Combine(parentDirectory, backupKind);
        Directory.CreateDirectory(backupParent);
        for (var attempt = 0; attempt < 100; attempt++)
        {
            var suffix = attempt == 0 ? string.Empty : $"-{attempt}";
            var candidate = Path.Combine(backupParent, $"{DateTimeOffset.UtcNow:yyyyMMddHHmmssffff}{suffix}");
            if (Directory.Exists(candidate))
            {
                continue;
            }

            Directory.CreateDirectory(candidate);
            return candidate;
        }

        throw new IOException($"Could not create a unique {backupKind} backup directory.");
    }

    private static void TryDeleteTempFile(string tempPath)
    {
        try
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}

internal sealed record ZellijSampleShellStateStartupResult(
    ZellijSampleShellState? State,
    string? NoticeTitle,
    string? NoticeMessage,
    bool Fatal,
    bool SuppressSave)
{
    public static ZellijSampleShellStateStartupResult Restored(ZellijSampleShellState state) => new(state, null, null, Fatal: false, SuppressSave: false);

    public static ZellijSampleShellStateStartupResult Fresh(string? NoticeTitle = null, string? NoticeMessage = null, bool SuppressSave = false) =>
        new(null, NoticeTitle, NoticeMessage, Fatal: false, SuppressSave);

    public static ZellijSampleShellStateStartupResult FatalResult(string title, string message) => new(null, title, message, Fatal: true, SuppressSave: true);
}

internal sealed record ZellijSampleModalMessage(string Title, string Message);
