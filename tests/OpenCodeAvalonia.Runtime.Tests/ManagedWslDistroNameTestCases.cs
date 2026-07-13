namespace OpenCodeAvalonia.Runtime.Tests;

public static class ManagedWslDistroNameTestCases
{
    public static IReadOnlyList<(string DistroName, bool Expected)> Cases { get; } =
    [
        ("Ubuntu", true),
        ("Ubuntu-24.04", true),
        ("Ubuntu-Preview_1", true),
        ("Ubuntu-a-b.c_9", true),
        (string.Empty, false),
        ("Ubuntu-", false),
        (" Ubuntu", false),
        ("Ubuntu ", false),
        ("Ubuntu-24 04", false),
        ("Ubuntu-24.04&whoami", false),
        ("Ubuntu-24.04|whoami", false),
        ("Ubuntu-24.04;whoami", false),
        ("Ubuntu-24.04>out", false),
        ("Ubuntu-24.04$HOME", false),
        ("Ubuntu-24.04\"", false),
        ("Ubuntu-24/04", false),
        ("Ubuntu-24\\04", false),
        ("Ubuntu-24.04%PATH%", false),
        ("Ubuntu-é", false),
        ("Ubuntu-２４", false),
        ("ubuntu", false),
        ("UBUNTU", false),
        ("uBuntu", false),
        ("ubuntu-24.04", false),
        ("UBUNTU-24.04", false),
        ("uBuntu-24.04", false),
        ("Ubuntu-24.04\0", false),
        ("Ubuntu-24.04\n", false),
        ("Ubuntu-24.04\u001b", false),
    ];

    public static TheoryData<string, bool> All { get; } = CreateTheoryData();

    private static TheoryData<string, bool> CreateTheoryData()
    {
        var data = new TheoryData<string, bool>();
        foreach (var (distroName, expected) in Cases)
        {
            data.Add(distroName, expected);
        }

        return data;
    }
}
