using System.Text.Json;
using TurnInlay.Core;

namespace TurnInlay.ZellijSampleHost;

internal static class ZellijSampleShellStateStore
{
    private static readonly JsonSerializerOptions ShellStateJsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    private static readonly TimeSpan StaleTempCleanupAge = TimeSpan.FromHours(6);
    private static readonly object HeldLockPathsGate = new();
    private static readonly HashSet<string> HeldLockPaths = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> ReservedDefaultStateBackupDirectories = new(StringComparer.OrdinalIgnoreCase)
    {
        "corruption",
        ZellijSampleHostEnvironmentMetadata.FileName,
        "reset",
    };

    internal static Action<ZellijSampleShellStateStoreFaultPoint>? FaultInjectorForTesting { get; set; }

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

        try
        {
            ZellijSampleHostEnvironmentMetadata.WriteIfEnvironmentRootOwned(settings, DateTimeOffset.UtcNow);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return ZellijSampleShellStateStartupResult.FatalResult(
                "Zellij SampleHost environment metadata startup failed",
                $"Environment metadata could not be written. Shell state was not loaded or overwritten. {ex.Message}");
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
        Save(filePath, Serialize(state));
    }

    internal static byte[] Serialize(ZellijSampleShellState state)
    {
        return JsonSerializer.SerializeToUtf8Bytes(state, ShellStateJsonOptions);
    }

    internal static void Save(string filePath, ReadOnlySpan<byte> serializedState)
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
            using (var stream = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            {
                stream.Write(serializedState);
                stream.Flush(flushToDisk: true);
            }

            FaultInjectorForTesting?.Invoke(ZellijSampleShellStateStoreFaultPoint.AfterTempFileFlushed);
            if (File.Exists(targetPath))
            {
                FaultInjectorForTesting?.Invoke(ZellijSampleShellStateStoreFaultPoint.BeforeReplaceExistingTarget);
                File.Replace(tempPath, targetPath, null);
            }
            else
            {
                FaultInjectorForTesting?.Invoke(ZellijSampleShellStateStoreFaultPoint.BeforeMoveNewTarget);
                File.Move(tempPath, targetPath, overwrite: false);
            }
        }
        finally
        {
            TryDeleteTempFile(tempPath);
        }
    }

    internal static ZellijSampleShellStateLock TryAcquireLock(string filePath)
    {
        try
        {
            var targetPath = Path.GetFullPath(filePath);
            var directory = Path.GetDirectoryName(targetPath);
            if (string.IsNullOrWhiteSpace(directory))
            {
                return ZellijSampleShellStateLock.Failed("Shell-state path must include a directory.");
            }

            Directory.CreateDirectory(directory);
            var lockPath = GetLockPath(targetPath);
            lock (HeldLockPathsGate)
            {
                if (!HeldLockPaths.Add(lockPath))
                {
                    return ZellijSampleShellStateLock.Failed("The shell-state lock is already held by this process.");
                }
            }

            try
            {
                var stream = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                return ZellijSampleShellStateLock.CreateAcquired(lockPath, stream);
            }
            catch
            {
                ReleaseHeldLockPath(lockPath);
                throw;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return ZellijSampleShellStateLock.Failed(ex.Message);
        }
    }

    internal static int CleanupStaleTempFiles(string filePath, DateTimeOffset now)
    {
        var targetPath = Path.GetFullPath(filePath);
        var directory = Path.GetDirectoryName(targetPath);
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
        {
            return 0;
        }

        var deleted = 0;
        foreach (var tempPath in Directory.EnumerateFiles(directory, GetTempSearchPattern(targetPath)))
        {
            try
            {
                var lastWrite = File.GetLastWriteTimeUtc(tempPath);
                if (now - new DateTimeOffset(lastWrite, TimeSpan.Zero) < StaleTempCleanupAge)
                {
                    continue;
                }

                File.Delete(tempPath);
                deleted++;
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        return deleted;
    }

    internal static bool IsValidShellState(ZellijSampleShellState? state)
    {
        if (state is null
            || state.SchemaVersion != ZellijSampleShellState.CurrentSchemaVersion
            || state.Tabs is null
            || state.Tabs.Count == 0
            || state.PromptHistory is null
            || state.PromptHistory.Any(draft => !IsValidPrompt(draft))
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
                    || pane.PromptDraft is not null && !IsValidPrompt(pane.PromptDraft)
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

    private static bool IsValidPrompt(TurnInlayEditablePrompt? draft)
    {
        if (draft?.Text is null || draft.Parts is null) return false;
        foreach (var part in draft.Parts)
        {
            if (part is null) return false;
            if (TurnInlayEditablePrompts.Mention(part) is { } mention
                && (mention.Text is null || mention.Start < 0 || mention.End < mention.Start || mention.End > draft.Text.Length))
                return false;
            if (part switch
                {
                    TurnInlayPromptFilePart file => string.IsNullOrWhiteSpace(file.Url) || string.IsNullOrWhiteSpace(file.MimeType),
                    TurnInlayPromptAgentMentionPart agent => string.IsNullOrWhiteSpace(agent.AgentName),
                    TurnInlayPromptSkillPart skill => string.IsNullOrWhiteSpace(skill.Id),
                    TurnInlayPromptTextPart text => text.Text is null,
                    _ => true,
                }) return false;
        }
        return true;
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
                panes)
            {
                WorkspaceDefaultModel = ReadModelSelection(tabElement, "workspaceDefaultModel"),
                WorkspaceTarget = ReadWorkspaceTarget(tabElement, "workspaceTarget"),
                WorkspaceIconId = TryReadOptionalString(tabElement, "workspaceIconId"),
            });
        }

        return new ZellijSampleShellState(
            schemaVersion,
            activeTabId,
            TryReadOptionalString(root, "primaryWorkspaceId"),
            workspaceHeadersOnLeft,
            nextWorkspaceOrdinal,
            tabs)
        {
            PromptHistory = root.TryGetProperty("promptHistory", out var history)
                ? (history.Deserialize<TurnInlayEditablePrompt[]>(ShellStateJsonOptions) ?? []).TakeLast(50).ToArray() : [],
        };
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
                TryReadOptionalString(paneElement, "existingSessionId"))
            {
                PreferredModel = ReadModelSelection(paneElement, "preferredModel"),
                SessionRunTarget = ReadSessionRunTarget(paneElement),
                CustomTitleOverride = NormalizeOptionalString(TryReadOptionalString(paneElement, "customTitleOverride")),
                WorkspaceOverrideTarget = ReadWorkspaceTarget(paneElement, "workspaceOverrideTarget"),
                SessionBinding = ReadSessionBinding(paneElement),
                SubagentPanelsFixedRecentCount = TryReadOptionalInt32(paneElement, "subagentPanelsFixedRecentCount") ?? 0,
                SubagentPanelsMode = ReadSubagentPanelsMode(paneElement),
                SubagentActivationRegistry = ReadSubagentActivationRegistry(paneElement),
                SubagentSourcePaneId = NormalizeOptionalString(TryReadOptionalString(paneElement, "subagentSourcePaneId")),
                SubagentSlotIndex = TryReadOptionalInt32(paneElement, "subagentSlotIndex"),
                SubagentSessionReference = ReadSubagentSessionReference(paneElement),
                SubagentActivationOrdinal = TryReadOptionalInt64(paneElement, "subagentActivationOrdinal"),
                PromptDraft = ReadPromptDraft(paneElement),
            });
        }

        panes = results;
        return true;
    }

    private static ZellijSampleSubagentPanelsMode ReadSubagentPanelsMode(JsonElement paneElement)
    {
        if (paneElement.TryGetProperty("subagentPanelsMode", out var modeElement)
            && modeElement.ValueKind == JsonValueKind.Number
            && modeElement.TryGetInt32(out var numeric)
            && Enum.IsDefined(typeof(ZellijSampleSubagentPanelsMode), numeric))
        {
            return (ZellijSampleSubagentPanelsMode)numeric;
        }

        var raw = TryReadOptionalString(paneElement, "subagentPanelsMode");
        if (Enum.TryParse<ZellijSampleSubagentPanelsMode>(raw, ignoreCase: true, out var parsed))
        {
            return parsed;
        }

        return ZellijSampleSubagentPanelsMode.Off;
    }

    private static IReadOnlyList<ZellijSampleSubagentActivationState> ReadSubagentActivationRegistry(JsonElement paneElement)
    {
        if (!paneElement.TryGetProperty("subagentActivationRegistry", out var registryElement)
            || registryElement.ValueKind != JsonValueKind.Array)
        {
            return Array.Empty<ZellijSampleSubagentActivationState>();
        }

        var results = new List<ZellijSampleSubagentActivationState>();
        foreach (var item in registryElement.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object
                || !item.TryGetProperty("reference", out var referenceElement))
            {
                continue;
            }

            var reference = ReadSessionReferenceObject(referenceElement);
            var ordinal = TryReadOptionalInt64(item, "activationOrdinal");
            if (reference is not null && ordinal is not null)
            {
                results.Add(new ZellijSampleSubagentActivationState(reference, ordinal.Value));
            }
        }

        return results;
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

    private static TurnInlayModelSelection? ReadModelSelection(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var modelElement)
            || modelElement.ValueKind != JsonValueKind.Object
            || !TryReadString(modelElement, "providerId", out var providerId)
            || !TryReadString(modelElement, "modelId", out var modelId))
        {
            return null;
        }

        providerId = providerId.Trim();
        modelId = modelId.Trim();
        if (providerId.Length == 0 || modelId.Length == 0)
        {
            return null;
        }

        return new TurnInlayModelSelection(
            providerId,
            modelId,
            NormalizeOptionalString(TryReadOptionalString(modelElement, "variant")));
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

    private static ZellijSampleWorkspaceTargetState? ReadWorkspaceTarget(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var targetElement)
            || targetElement.ValueKind != JsonValueKind.Object
            || !TryReadWorkspaceTargetKind(targetElement, "kind", out var kind))
        {
            return null;
        }

        return new ZellijSampleWorkspaceTargetState(
            kind,
            NormalizeOptionalString(TryReadOptionalString(targetElement, "authority")),
            NormalizeOptionalString(TryReadOptionalString(targetElement, "endpointUrl")),
            NormalizeOptionalString(TryReadOptionalString(targetElement, "serverPath")),
            ReadAcquisitionKind(targetElement, kind));
    }

    private static ZellijSampleSessionBindingState? ReadSessionBinding(JsonElement element)
    {
        if (!element.TryGetProperty("sessionBinding", out var bindingElement)
            || bindingElement.ValueKind != JsonValueKind.Object
            || !TryReadWorkspaceTargetKind(bindingElement, "targetKind", out var kind)
            || !TryReadString(bindingElement, "serverPath", out var serverPath)
            || string.IsNullOrWhiteSpace(serverPath))
        {
            return null;
        }

        return new ZellijSampleSessionBindingState(
            kind,
            NormalizeOptionalString(TryReadOptionalString(bindingElement, "authority")),
            serverPath.Trim(),
            NormalizeOptionalString(TryReadOptionalString(bindingElement, "endpointUrl")),
            ReadAcquisitionKind(bindingElement, kind));
    }

    private static TurnInlaySessionReference? ReadSubagentSessionReference(JsonElement element)
    {
        if (!element.TryGetProperty("subagentSessionReference", out var referenceElement)
            || referenceElement.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        return ReadSessionReferenceObject(referenceElement);
    }

    private static TurnInlaySessionReference? ReadSessionReferenceObject(JsonElement referenceElement)
    {
        if (!TryReadString(referenceElement, "sessionId", out var sessionId)
            || string.IsNullOrWhiteSpace(sessionId))
        {
            return null;
        }

        return new TurnInlaySessionReference(
            sessionId.Trim(),
            NormalizeOptionalString(TryReadOptionalString(referenceElement, "parentSessionId")),
            NormalizeOptionalString(TryReadOptionalString(referenceElement, "title")),
            NormalizeOptionalString(TryReadOptionalString(referenceElement, "description")),
            NormalizeOptionalString(TryReadOptionalString(referenceElement, "agent")),
            ReadModelSelection(referenceElement, "model"),
            NormalizeOptionalString(TryReadOptionalString(referenceElement, "sourceMessageId")),
            NormalizeOptionalString(TryReadOptionalString(referenceElement, "sourceToolCallId")));
    }

    private static TurnInlayRuntimeAcquisitionKind ReadAcquisitionKind(JsonElement element, ZellijSampleWorkspaceTargetKind targetKind)
    {
        if (element.TryGetProperty("acquisitionKind", out var property))
        {
            if (property.ValueKind == JsonValueKind.Number
                && property.TryGetInt32(out var value)
                && Enum.IsDefined(typeof(TurnInlayRuntimeAcquisitionKind), value))
            {
                return (TurnInlayRuntimeAcquisitionKind)value;
            }

            if (property.ValueKind == JsonValueKind.String
                && Enum.TryParse(property.GetString(), ignoreCase: true, out TurnInlayRuntimeAcquisitionKind parsed))
            {
                return parsed;
            }
        }

        return targetKind == ZellijSampleWorkspaceTargetKind.WslDistro
            ? TurnInlayRuntimeAcquisitionKind.ExternalEndpoint
            : TurnInlayRuntimeAcquisitionKind.BuiltInCurrentRid;
    }

    private static bool TryReadWorkspaceTargetKind(JsonElement element, string propertyName, out ZellijSampleWorkspaceTargetKind kind)
    {
        kind = ZellijSampleWorkspaceTargetKind.LocalCurrentRid;
        if (!element.TryGetProperty(propertyName, out var property))
        {
            return false;
        }

        if (property.ValueKind == JsonValueKind.Number
            && property.TryGetInt32(out var value)
            && Enum.IsDefined(typeof(ZellijSampleWorkspaceTargetKind), value))
        {
            kind = (ZellijSampleWorkspaceTargetKind)value;
            return true;
        }

        if (property.ValueKind == JsonValueKind.String
            && Enum.TryParse(property.GetString(), ignoreCase: true, out kind))
        {
            return true;
        }

        return false;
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

    private static bool TryReadInt32(JsonElement element, string propertyName, out int value)
    {
        value = 0;
        return element.TryGetProperty(propertyName, out var property)
            && property.ValueKind == JsonValueKind.Number
            && property.TryGetInt32(out value);
    }

    private static int? TryReadOptionalInt32(JsonElement element, string propertyName)
    {
        return TryReadInt32(element, propertyName, out var value) ? value : null;
    }

    private static long? TryReadOptionalInt64(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out var property)
            && property.ValueKind == JsonValueKind.Number
            && property.TryGetInt64(out var value)
            ? value
            : null;
    }

    private static string? NormalizeOptionalString(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static TurnInlayEditablePrompt? ReadPromptDraft(JsonElement pane)
    {
        if (pane.TryGetProperty("promptDraft", out var draft) && draft.ValueKind != JsonValueKind.Null)
            return draft.Deserialize<TurnInlayEditablePrompt>(ShellStateJsonOptions);
        // Preserve existing saved user text at the one load boundary; all writes use the structured shape.
        return TryReadOptionalString(pane, "promptDraftText") is { Length: > 0 } text ? new(text, []) : null;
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
            .Where(entry => !IsReservedDefaultStateEntry(shellStatePath, entry))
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

    private static bool IsReservedDefaultStateEntry(string shellStatePath, string entry)
    {
        var name = Path.GetFileName(entry);
        return ReservedDefaultStateBackupDirectories.Contains(name)
            || IsSampleOwnedTransientName(Path.GetFullPath(shellStatePath), name);
    }

    private static bool IsSampleOwnedTransientName(string targetPath, string name)
    {
        return string.Equals(name, Path.GetFileName(GetLockPath(targetPath)), StringComparison.OrdinalIgnoreCase)
            || MatchesTempPattern(targetPath, name);
    }

    private static bool MatchesTempPattern(string targetPath, string name)
    {
        var prefix = $".{Path.GetFileName(targetPath)}.";
        return name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            && name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase);
    }

    private static string GetTempSearchPattern(string targetPath)
    {
        return $".{Path.GetFileName(targetPath)}.*.tmp";
    }

    private static string GetLockPath(string targetPath)
    {
        var directory = Path.GetDirectoryName(targetPath) ?? string.Empty;
        return Path.Combine(directory, $".{Path.GetFileName(targetPath)}.lock");
    }

    internal static void ReleaseHeldLockPath(string lockPath)
    {
        lock (HeldLockPathsGate)
        {
            HeldLockPaths.Remove(lockPath);
        }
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

internal sealed record ZellijSampleModalMessage(string Title, string Message, string? Details = null);

internal enum ZellijSampleShellStateStoreFaultPoint
{
    AfterTempFileFlushed,
    BeforeReplaceExistingTarget,
    BeforeMoveNewTarget,
}

internal sealed class ZellijSampleShellStateLock : IDisposable
{
    private readonly FileStream? _stream;

    private ZellijSampleShellStateLock(bool acquired, string? lockPath, string? failureMessage, FileStream? stream)
    {
        Acquired = acquired;
        LockPath = lockPath;
        FailureMessage = failureMessage;
        _stream = stream;
    }

    public bool Acquired { get; }

    public string? LockPath { get; }

    public string? FailureMessage { get; }

    public static ZellijSampleShellStateLock CreateAcquired(string lockPath, FileStream stream) => new(true, lockPath, null, stream);

    public static ZellijSampleShellStateLock Failed(string failureMessage) => new(false, null, failureMessage, null);

    public void Dispose()
    {
        if (_stream is null)
        {
            return;
        }

        try
        {
            _stream.Dispose();
        }
        finally
        {
            if (LockPath is not null)
            {
                ZellijSampleShellStateStore.ReleaseHeldLockPath(LockPath);
            }
        }
    }
}
