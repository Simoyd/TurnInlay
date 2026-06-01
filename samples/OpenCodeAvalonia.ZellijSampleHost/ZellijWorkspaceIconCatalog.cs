using Avalonia.Media;

namespace OpenCodeAvalonia.ZellijSampleHost;

internal static class ZellijWorkspaceIconCatalog
{
    public const string DefaultIconId = "default";

    // Path data is from the Bootstrap Icons MIT-licensed set; see the repository NOTICE file.
    private static readonly ZellijWorkspaceIconDefinition[] IconDefinitions =
    [
        New(DefaultIconId, "Default", "Default workspace icon", null),
        New("folder", "Folder", "Folder workspace icon", "M9.828 4a3 3 0 0 1-2.12-.879l-.83-.828A1 1 0 0 0 6.173 2H2.5A1.5 1.5 0 0 0 1 3.5v9A1.5 1.5 0 0 0 2.5 14h11a1.5 1.5 0 0 0 1.5-1.5v-7A1.5 1.5 0 0 0 13.5 4z"),
        New("repo", "Repo", "Repo workspace icon", "M11.5 2.5a2.5 2.5 0 1 1 .988 4.496A4.5 4.5 0 0 1 8 11.5v.55a2.5 2.5 0 1 1-1 0V4.95a2.5 2.5 0 1 1 1 0V8.5a3.5 3.5 0 0 0 3.5-3.5v-.05A2.5 2.5 0 0 1 11.5 2.5M7.5 1a1.5 1.5 0 1 0 0 3 1.5 1.5 0 0 0 0-3m0 12a1.5 1.5 0 1 0 0 3 1.5 1.5 0 0 0 0-3m4-9a1.5 1.5 0 1 0 0 3 1.5 1.5 0 0 0 0-3"),
        New("code", "Code", "Code workspace icon", "M5.854 4.854a.5.5 0 1 0-.708-.708l-3.5 3.5a.5.5 0 0 0 0 .708l3.5 3.5a.5.5 0 0 0 .708-.708L2.707 8zm4.292 0a.5.5 0 0 1 .708-.708l3.5 3.5a.5.5 0 0 1 0 .708l-3.5 3.5a.5.5 0 0 1-.708-.708L13.293 8z"),
        New("app", "App", "App workspace icon", "M11 2a3 3 0 0 1 3 3v6a3 3 0 0 1-3 3H5a3 3 0 0 1-3-3V5a3 3 0 0 1 3-3zm-6 1a2 2 0 0 0-2 2v6a2 2 0 0 0 2 2h6a2 2 0 0 0 2-2V5a2 2 0 0 0-2-2z"),
        New("frontend", "Frontend", "Frontend workspace icon", "M2 4a2 2 0 0 1 2-2h8a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2zm2-1a1 1 0 0 0-1 1v1h10V4a1 1 0 0 0-1-1zm9 3H3v6a1 1 0 0 0 1 1h8a1 1 0 0 0 1-1z"),
        New("backend", "Backend", "Backend workspace icon", "M1 2a1 1 0 0 1 1-1h12a1 1 0 0 1 1 1v4a1 1 0 0 1-1 1H2a1 1 0 0 1-1-1zm0 8a1 1 0 0 1 1-1h12a1 1 0 0 1 1 1v4a1 1 0 0 1-1 1H2a1 1 0 0 1-1-1zm3.5-5a.5.5 0 1 0 0-1 .5.5 0 0 0 0 1m0 8a.5.5 0 1 0 0-1 .5.5 0 0 0 0 1M2 2v4h12V2zm0 8v4h12v-4z"),
        New("mobile", "Mobile", "Mobile workspace icon", "M11 1a1 1 0 0 1 1 1v12a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V2a1 1 0 0 1 1-1zM5 0a2 2 0 0 0-2 2v12a2 2 0 0 0 2 2h6a2 2 0 0 0 2-2V2a2 2 0 0 0-2-2zm3 14a1 1 0 1 0 0-2 1 1 0 0 0 0 2"),
        New("desktop", "Desktop", "Desktop workspace icon", "M0 4s0-2 2-2h12s2 0 2 2v6s0 2-2 2h-4v1h2.5a.5.5 0 0 1 0 1h-9a.5.5 0 0 1 0-1H6v-1H2s-2 0-2-2zm1 0v6s0 1 1 1h12s1 0 1-1V4s0-1-1-1H2S1 3 1 4"),
        New("terminal", "CLI", "CLI workspace icon", "M6.354 6.354a.5.5 0 0 0-.708-.708L3.293 8l2.353 2.354a.5.5 0 0 0 .708-.708L4.707 8zm1.146 3.146a.5.5 0 0 0 0 1h5a.5.5 0 0 0 0-1z M0 3a2 2 0 0 1 2-2h12a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H2a2 2 0 0 1-2-2zm2-1a1 1 0 0 0-1 1v10a1 1 0 0 0 1 1h12a1 1 0 0 0 1-1V3a1 1 0 0 0-1-1z"),
        New("library", "Library", "Library workspace icon", "M2 2a2 2 0 0 1 2-2h8a2 2 0 0 1 2 2v12.5a.5.5 0 0 1-.777.416L8 11.101l-5.223 3.815A.5.5 0 0 1 2 14.5zm2-1a1 1 0 0 0-1 1v11.516l4.705-3.437a.5.5 0 0 1 .59 0L13 13.516V2a1 1 0 0 0-1-1z"),
        New("platform", "Platform", "Platform workspace icon", "M8.235 1.559a.5.5 0 0 0-.47 0l-7.5 3.25a.5.5 0 0 0 0 .917L8 9.07l7.735-3.344a.5.5 0 0 0 0-.917zM1.515 5.267 8 2.457l6.485 2.81L8 8.077zM.265 8.309a.5.5 0 0 1 .66-.26L8 11.07l7.075-3.021a.5.5 0 1 1 .39.92l-7.27 3.105a.5.5 0 0 1-.39 0L.535 8.969a.5.5 0 0 1-.27-.66m0 3a.5.5 0 0 1 .66-.26L8 14.07l7.075-3.021a.5.5 0 1 1 .39.92l-7.27 3.105a.5.5 0 0 1-.39 0L.535 11.969a.5.5 0 0 1-.27-.66"),
        New("infra", "Infra", "Infra workspace icon", "M6 3.5A1.5 1.5 0 1 1 9 3.5 1.5 1.5 0 0 1 6 3.5M8.5 6h-1v1.5h-4A1.5 1.5 0 0 0 2 9v1.5h1V9a.5.5 0 0 1 .5-.5h4v2h1v-2h4a.5.5 0 0 1 .5.5v1.5h1V9a1.5 1.5 0 0 0-1.5-1.5h-4zM0 12.5A1.5 1.5 0 1 1 3 12.5 1.5 1.5 0 0 1 0 12.5m6.5 0A1.5 1.5 0 1 1 9.5 12.5a1.5 1.5 0 0 1-3 0m6.5 0A1.5 1.5 0 1 1 16 12.5a1.5 1.5 0 0 1-3 0"),
        New("automation", "Automation", "Automation workspace icon", "M8 4.754a3.246 3.246 0 1 0 0 6.492 3.246 3.246 0 0 0 0-6.492M5.754 8a2.246 2.246 0 1 1 4.492 0 2.246 2.246 0 0 1-4.492 0 M9.796 1.343c-.527-1.79-3.065-1.79-3.592 0l-.094.319a.873.873 0 0 1-1.255.52l-.292-.16c-1.64-.892-3.433.902-2.54 2.541l.159.292a.873.873 0 0 1-.52 1.255l-.319.094c-1.79.527-1.79 3.065 0 3.592l.319.094a.873.873 0 0 1 .52 1.255l-.16.292c-.892 1.64.902 3.433 2.541 2.54l.292-.159a.873.873 0 0 1 1.255.52l.094.319c.527 1.79 3.065 1.79 3.592 0l.094-.319a.873.873 0 0 1 1.255-.52l.292.16c1.64.893 3.433-.902 2.54-2.541l-.159-.292a.873.873 0 0 1 .52-1.255l.319-.094c1.79-.527 1.79-3.065 0-3.592l-.319-.094a.873.873 0 0 1-.52-1.255l.16-.292c.893-1.64-.902-3.433-2.541-2.54l-.292.159a.873.873 0 0 1-1.255-.52z"),
        New("tools", "Tools", "Tools workspace icon", "M.102 2.223A3.004 3.004 0 0 0 3.78 5.897l6.341 6.252a3 3 0 0 0 4.242-4.242L8.112 1.566A3.004 3.004 0 0 0 4.435.102l1.88 1.88-1.414 1.414zM13.657 8.95a2 2 0 1 1-2.828 2.828L4.486 5.435A2.004 2.004 0 0 1 2.005 2.89L4.9 5.485 5.485 4.9 2.89 2.005a2.004 2.004 0 0 1 2.545 2.48z"),
        New("integration", "Connectors", "Connectors workspace icon", "M6 0a.5.5 0 0 1 .5.5V3h3V.5a.5.5 0 0 1 1 0V3h1a.5.5 0 0 1 .5.5V6a4 4 0 0 1-3.5 3.969V13a2 2 0 0 1-4 0V9.969A4 4 0 0 1 1 6V3.5a.5.5 0 0 1 .5-.5h1V.5a.5.5 0 0 1 1 0V3h3V.5A.5.5 0 0 1 6 0M2 4v2a3 3 0 1 0 6 0V4z"),
        New("data", "Data", "Data workspace icon", "M4.318 2.687C5.234 2.271 6.536 2 8 2s2.766.27 3.682.687C12.644 3.125 13 3.627 13 4s-.356.875-1.318 1.313C10.766 5.729 9.464 6 8 6s-2.766-.27-3.682-.687C3.356 4.875 3 4.373 3 4s.356-.875 1.318-1.313M13 5.698V7c0 .374-.356.875-1.318 1.313C10.766 8.729 9.464 9 8 9s-2.766-.27-3.682-.687C3.356 7.875 3 7.373 3 7V5.698c.271.202.58.378.904.525C4.978 6.711 6.427 7 8 7s3.022-.289 4.096-.777c.324-.147.633-.323.904-.525M14 4c0-1.007-.875-1.755-1.904-2.223C11.022 1.289 9.573 1 8 1s-3.022.289-4.096.777C2.875 2.245 2 2.993 2 4v8c0 1.007.875 1.755 1.904 2.223C4.978 14.711 6.427 15 8 15s3.022-.289 4.096-.777C13.125 13.755 14 13.007 14 12zm-1 4.698V10c0 .374-.356.875-1.318 1.313C10.766 11.729 9.464 12 8 12s-2.766-.27-3.682-.687C3.356 10.875 3 10.373 3 10V8.698c.271.202.58.378.904.525C4.978 9.711 6.427 10 8 10s3.022-.289 4.096-.777c.324-.147.633-.323.904-.525m0 3V12c0 .374-.356.875-1.318 1.313C10.766 13.729 9.464 14 8 14s-2.766-.27-3.682-.687C3.356 12.875 3 12.373 3 12v-.302c.271.202.58.378.904.525C4.978 12.711 6.427 13 8 13s3.022-.289 4.096-.777c.324-.147.633-.323.904-.525"),
        New("analytics", "Analytics", "Analytics workspace icon", "M11 2a1 1 0 0 1 1-1h2a1 1 0 0 1 1 1v12h.5a.5.5 0 0 1 0 1H.5a.5.5 0 0 1 0-1H1v-3a1 1 0 0 1 1-1h2a1 1 0 0 1 1 1v3h1V7a1 1 0 0 1 1-1h2a1 1 0 0 1 1 1v7h1zm1 12h2V2h-2zm-5 0h2V7H7zm-5 0h2v-3H2z"),
        New("docs", "Docs", "Docs workspace icon", "M1 2.828c.885-.37 2.154-.828 4-.828 1.846 0 3.115.458 4 .828V14c-.885-.37-2.154-.828-4-.828-1.846 0-3.115.458-4 .828zm8 0c.885-.37 2.154-.828 4-.828 1.846 0 3.115.458 4 .828V14c-.885-.37-2.154-.828-4-.828-1.846 0-3.115.458-4 .828z"),
        New("research", "Research", "Research workspace icon", "M11.742 10.344a6.5 6.5 0 1 0-1.397 1.398 1 1 0 0 0 .115.098l3.85 3.85a1 1 0 0 0 1.415-1.414l-3.85-3.85a1 1 0 0 0-.133-.082M12 6.5a5.5 5.5 0 1 1-11 0 5.5 5.5 0 0 1 11 0"),
        New("design", "Design", "Design workspace icon", "M8 5a1.5 1.5 0 1 0 0-3 1.5 1.5 0 0 0 0 3m4 3a1.5 1.5 0 1 0 0-3 1.5 1.5 0 0 0 0 3M5.5 8a1.5 1.5 0 1 0 0-3 1.5 1.5 0 0 0 0 3m.5 4a1.5 1.5 0 1 0 0-3 1.5 1.5 0 0 0 0 3m2 .5c0 1.5 1 2.5 2.5 2.5H12a4 4 0 0 0 4-4c0-4.418-3.582-8-8-8S0 6.582 0 11c0 2.21 1.79 4 4 4h.5C6 15 7 14 8 12.5m-3.5 1.5H4a3 3 0 0 1-3-3c0-3.866 3.134-7 7-7s7 3.134 7 7a3 3 0 0 1-3 3h-1.5c-.966 0-1.5-.534-1.5-1.5 0-1.5-1-2.5-2.5-2.5S5 11 5 12.5c0 .966-.534 1.5-1.5 1.5"),
        New("security", "Security", "Security workspace icon", "M5.338 1.59 8 0l2.662 1.59c.456.272.957.46 1.478.554l1.82.33c.406.074.704.428.704.84v3.17c0 4.09-2.49 7.77-6.294 9.28a1 1 0 0 1-.74 0C3.826 14.254 1.336 10.574 1.336 6.484v-3.17c0-.412.298-.766.704-.84l1.82-.33a4.7 4.7 0 0 0 1.478-.554"),
        New("quality", "Quality", "Quality workspace icon", "M10.854 7.146a.5.5 0 0 1 0 .708l-3 3a.5.5 0 0 1-.708 0l-1.5-1.5a.5.5 0 1 1 .708-.708L7.5 9.793l2.646-2.647a.5.5 0 0 1 .708 0 M4 1.5H3a2 2 0 0 0-2 2V14a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V3.5a2 2 0 0 0-2-2h-1v1h1a1 1 0 0 1 1 1V14a1 1 0 0 1-1 1H3a1 1 0 0 1-1-1V3.5a1 1 0 0 1 1-1h1z M9.5 1a.5.5 0 0 1 .5.5v1a.5.5 0 0 1-.5.5h-3a.5.5 0 0 1-.5-.5v-1A.5.5 0 0 1 6.5 1zm-3-1A1.5 1.5 0 0 0 5 1.5v1A1.5 1.5 0 0 0 6.5 4h3A1.5 1.5 0 0 0 11 2.5v-1A1.5 1.5 0 0 0 9.5 0z"),
        New("admin", "Admin", "Admin workspace icon", "M6.5 2a.5.5 0 0 0 0 1h3a.5.5 0 0 0 0-1zM11 8a3 3 0 1 1-6 0 3 3 0 0 1 6 0M4 14s-1 0-1-1 1-4 5-4 5 3 5 4-1 1-1 1z M14 1a1 1 0 0 1 1 1v12a1 1 0 0 1-1 1h-1.5a.5.5 0 0 1 0-1H14V2H2v12h1.5a.5.5 0 0 1 0 1H2a1 1 0 0 1-1-1V2a1 1 0 0 1 1-1z")
    ];

    public static IReadOnlyList<ZellijWorkspaceIconDefinition> All => IconDefinitions;

    public static bool IsKnownIconId(string? iconId)
    {
        return IconDefinitions.Any(icon => string.Equals(icon.Id, iconId, StringComparison.Ordinal));
    }

    public static string NormalizeIconId(string? iconId)
    {
        return IsKnownIconId(iconId) ? iconId! : DefaultIconId;
    }

    public static ZellijWorkspaceIconDefinition Resolve(string? iconId)
    {
        var normalizedId = NormalizeIconId(iconId);
        return IconDefinitions.Single(icon => string.Equals(icon.Id, normalizedId, StringComparison.Ordinal));
    }

    private static ZellijWorkspaceIconDefinition New(string id, string label, string accessibilityLabel, string? pathData)
    {
        return new ZellijWorkspaceIconDefinition(id, label, accessibilityLabel, pathData is null ? null : Geometry.Parse(pathData));
    }
}

internal sealed record ZellijWorkspaceIconDefinition(string Id, string Label, string AccessibilityLabel, Geometry? Geometry);
