using Avalonia.Controls;

namespace OpenCodeAvalonia.ZellijSampleHost.Tests;

public sealed class ZellijLayoutSizingTests
{
    [Theory]
    [MemberData(nameof(SiblingSizingCases))]
    public void CreateSiblingGridLengthsMapsPercentHintsToSiblingWeights(int?[] sizePercents, double[] expectedWeights)
    {
        var lengths = ZellijLayoutSizing.CreateSiblingGridLengths(sizePercents);

        Assert.Equal(expectedWeights.Length, lengths.Length);
        for (var i = 0; i < lengths.Length; i++)
        {
            Assert.Equal(GridUnitType.Star, lengths[i].GridUnitType);
            Assert.Equal(expectedWeights[i], lengths[i].Value, precision: 6);
        }
    }

    public static TheoryData<int?[], double[]> SiblingSizingCases => new()
    {
        { new int?[] { 60, null }, new[] { 60d, 40d } },
        { new int?[] { 50, null, null }, new[] { 50d, 25d, 25d } },
        { new int?[] { null, null, null }, new[] { 1d, 1d, 1d } },
        { new int?[] { 50, 25, 25 }, new[] { 50d, 25d, 25d } },
        { new int?[] { 80, 40, null }, new[] { 80d, 40d, 1d } },
    };
}
