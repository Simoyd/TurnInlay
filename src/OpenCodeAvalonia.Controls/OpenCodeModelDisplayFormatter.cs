using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

internal static class OpenCodeModelDisplayFormatter

{

    public static string? FormatConnectorModelVariant(OpenCodeModelSelection? selection)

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



        var text = $"{provider}/{model}";

        return string.IsNullOrWhiteSpace(variant) ? text : $"{text}/{variant.Trim()}";

    }

}
