using TurnInlay.Core;

namespace TurnInlay.Controls;

internal static class TurnInlayModelDisplayFormatter
{
    public static string? FormatConnectorModelVariant(TurnInlayModelSelection? selection)
    {
        return selection is null
            ? null
            : FormatConnectorModelVariant(selection.ProviderId, selection.ModelId, selection.Variant, null, null);
    }

    public static string? FormatConnectorModelVariant(
        string? providerId,
        string? modelId,
        string? variant,
        string? providerDisplayName,
        string? modelDisplayName)
    {
        var provider = string.IsNullOrWhiteSpace(providerDisplayName) ? providerId?.Trim() : providerDisplayName.Trim();
        var model = string.IsNullOrWhiteSpace(modelDisplayName) ? modelId?.Trim() : modelDisplayName.Trim();
        if (string.IsNullOrWhiteSpace(provider) || string.IsNullOrWhiteSpace(model))
        {
            return null;
        }

        var parts = new List<string> { provider, model };
        if (!string.IsNullOrWhiteSpace(variant))
        {
            parts.Add(variant.Trim());
        }

        return string.Join(" · ", parts);
    }
}
