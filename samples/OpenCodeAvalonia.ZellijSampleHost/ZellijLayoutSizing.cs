using Avalonia.Controls;

namespace OpenCodeAvalonia.ZellijSampleHost;

internal static class ZellijLayoutSizing
{
    internal static GridLength[] CreateSiblingGridLengths(IReadOnlyList<int?> sizePercents)
    {
        var lengths = new GridLength[sizePercents.Count];
        var explicitTotal = 0d;
        var unsizedCount = 0;

        for (var i = 0; i < sizePercents.Count; i++)
        {
            var sizePercent = sizePercents[i];
            if (sizePercent is > 0)
            {
                explicitTotal += sizePercent.Value;
            }
            else
            {
                unsizedCount++;
            }
        }

        if (explicitTotal == 0d)
        {
            for (var i = 0; i < lengths.Length; i++)
            {
                lengths[i] = GridLength.Star;
            }

            return lengths;
        }

        var unsizedWeight = unsizedCount > 0 && explicitTotal < 100d
            ? (100d - explicitTotal) / unsizedCount
            : 1d;

        for (var i = 0; i < sizePercents.Count; i++)
        {
            var sizePercent = sizePercents[i];
            var weight = sizePercent is > 0 ? sizePercent.Value : unsizedWeight;
            lengths[i] = new GridLength(weight, GridUnitType.Star);
        }

        return lengths;
    }
}
