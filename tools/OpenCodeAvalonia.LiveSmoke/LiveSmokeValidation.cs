using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.LiveSmoke;

internal static class LiveSmokeValidation
{
    internal static OpenCodeModelSelection RequireExactSelection(
        OpenCodeSessionCapabilities capabilities,
        string agent,
        string providerId,
        string modelId,
        string variant)
    {
        var agents = capabilities.AvailableAgents
            .Where(option => string.Equals(option.Name, agent, StringComparison.Ordinal))
            .ToArray();
        if (agents.Length != 1 || !agents[0].IsPrimarySelectable)
        {
            throw new InvalidOperationException($"Exact primary-selectable agent '{agent}' is unavailable or ambiguous.");
        }

        var models = capabilities.AvailableModels
            .Where(option => string.Equals(option.ProviderId, providerId, StringComparison.Ordinal)
                && string.Equals(option.ModelId, modelId, StringComparison.Ordinal))
            .ToArray();
        if (models.Length != 1)
        {
            throw new InvalidOperationException($"Exact model '{providerId}/{modelId}' is unavailable or ambiguous.");
        }

        if (!models[0].Variants.Contains(variant, StringComparer.Ordinal))
        {
            throw new InvalidOperationException($"Exact variant '{variant}' is unavailable for '{providerId}/{modelId}'.");
        }

        var selection = new OpenCodeModelSelection(providerId, modelId, variant);
        if (!string.Equals(capabilities.CurrentAgent, agent, StringComparison.Ordinal)
            || capabilities.CurrentModel is not { } currentModel
            || !IsExactModel(currentModel, selection)
            || !string.Equals(capabilities.CurrentVariant, variant, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The runtime did not retain the exact requested agent/model/variant as its current run target.");
        }

        return selection;
    }

    internal static bool HasExactResponseMetadata(
        OpenCodeMessage message,
        string agent,
        OpenCodeModelSelection selection)
    {
        return string.Equals(message.Metadata.Agent, agent, StringComparison.Ordinal)
            && message.Metadata.Model is { } model
            && IsExactModel(model, selection);
    }

    internal static string ReadText(OpenCodeMessage message)
    {
        return string.Join(
            Environment.NewLine,
            message.Parts.OfType<OpenCodeTextMessagePart>()
                .Select(part => part.Text?.Trim())
                .Where(text => !string.IsNullOrWhiteSpace(text)));
    }

    internal static bool IsCompletedGenericTaskWithoutActivitySummary(
        string? bodyText,
        string? statusText,
        bool hasActivitySummary)
    {
        if (hasActivitySummary || string.IsNullOrWhiteSpace(bodyText))
        {
            return false;
        }

        const string genericTaskPrefix = "Tool — task";
        var normalizedBody = bodyText.Trim();
        if (!normalizedBody.StartsWith(genericTaskPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var suffix = normalizedBody[genericTaskPrefix.Length..];
        if (suffix.Length > 0 && suffix[0] != ':')
        {
            return false;
        }

        return string.Equals(statusText?.Trim(), "— Completed", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsExactModel(OpenCodeModelSelection actual, OpenCodeModelSelection expected)
    {
        return string.Equals(actual.ProviderId, expected.ProviderId, StringComparison.Ordinal)
            && string.Equals(actual.ModelId, expected.ModelId, StringComparison.Ordinal)
            && string.Equals(actual.Variant, expected.Variant, StringComparison.Ordinal);
    }
}
