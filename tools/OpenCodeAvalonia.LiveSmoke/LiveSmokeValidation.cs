using System.Text.RegularExpressions;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.LiveSmoke;

internal static partial class LiveSmokeValidation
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

    internal static bool IsPongResponse(string? text)
    {
        return !string.IsNullOrWhiteSpace(text) && PongWord().IsMatch(text);
    }

    internal static bool HasActiveRunStatus(IEnumerable<string> visibleText)
    {
        return visibleText.Any(text => string.Equals(text, "Responding", StringComparison.Ordinal));
    }

    internal static string ReadText(OpenCodeMessage message)
    {
        return string.Join(
            Environment.NewLine,
            message.Parts.OfType<OpenCodeTextMessagePart>()
                .Select(part => part.Text?.Trim())
                .Where(text => !string.IsNullOrWhiteSpace(text)));
    }

    private static bool IsExactModel(OpenCodeModelSelection actual, OpenCodeModelSelection expected)
    {
        return string.Equals(actual.ProviderId, expected.ProviderId, StringComparison.Ordinal)
            && string.Equals(actual.ModelId, expected.ModelId, StringComparison.Ordinal)
            && string.Equals(actual.Variant, expected.Variant, StringComparison.Ordinal);
    }

    [GeneratedRegex(@"\bpong\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PongWord();
}
