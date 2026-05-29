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
        New("terminal", "Terminal", "Terminal workspace icon", "M6.354 6.354a.5.5 0 0 0-.708-.708L3.293 8l2.353 2.354a.5.5 0 0 0 .708-.708L4.707 8zm1.146 3.146a.5.5 0 0 0 0 1h5a.5.5 0 0 0 0-1z M0 3a2 2 0 0 1 2-2h12a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H2a2 2 0 0 1-2-2zm2-1a1 1 0 0 0-1 1v10a1 1 0 0 0 1 1h12a1 1 0 0 0 1-1V3a1 1 0 0 0-1-1z"),
        New("code", "Code", "Code workspace icon", "M5.854 4.854a.5.5 0 1 0-.708-.708l-3.5 3.5a.5.5 0 0 0 0 .708l3.5 3.5a.5.5 0 0 0 .708-.708L2.707 8zm4.292 0a.5.5 0 0 1 .708-.708l3.5 3.5a.5.5 0 0 1 0 .708l-3.5 3.5a.5.5 0 0 1-.708-.708L13.293 8z"),
        New("branch", "Branch", "Git branch", "M11.5 2.5a2.5 2.5 0 1 1 .988 4.496A4.5 4.5 0 0 1 8 11.5v.55a2.5 2.5 0 1 1-1 0V4.95a2.5 2.5 0 1 1 1 0V8.5a3.5 3.5 0 0 0 3.5-3.5v-.05A2.5 2.5 0 0 1 11.5 2.5M7.5 1a1.5 1.5 0 1 0 0 3 1.5 1.5 0 0 0 0-3m0 12a1.5 1.5 0 1 0 0 3 1.5 1.5 0 0 0 0-3m4-9a1.5 1.5 0 1 0 0 3 1.5 1.5 0 0 0 0-3"),
        New("database", "Database", "Database workspace icon", "M4.318 2.687C5.234 2.271 6.536 2 8 2s2.766.27 3.682.687C12.644 3.125 13 3.627 13 4s-.356.875-1.318 1.313C10.766 5.729 9.464 6 8 6s-2.766-.27-3.682-.687C3.356 4.875 3 4.373 3 4s.356-.875 1.318-1.313M13 5.698V7c0 .374-.356.875-1.318 1.313C10.766 8.729 9.464 9 8 9s-2.766-.27-3.682-.687C3.356 7.875 3 7.373 3 7V5.698c.271.202.58.378.904.525C4.978 6.711 6.427 7 8 7s3.022-.289 4.096-.777c.324-.147.633-.323.904-.525M14 4c0-1.007-.875-1.755-1.904-2.223C11.022 1.289 9.573 1 8 1s-3.022.289-4.096.777C2.875 2.245 2 2.993 2 4v8c0 1.007.875 1.755 1.904 2.223C4.978 14.711 6.427 15 8 15s3.022-.289 4.096-.777C13.125 13.755 14 13.007 14 12zm-1 4.698V10c0 .374-.356.875-1.318 1.313C10.766 11.729 9.464 12 8 12s-2.766-.27-3.682-.687C3.356 10.875 3 10.373 3 10V8.698c.271.202.58.378.904.525C4.978 9.711 6.427 10 8 10s3.022-.289 4.096-.777c.324-.147.633-.323.904-.525m0 3V12c0 .374-.356.875-1.318 1.313C10.766 13.729 9.464 14 8 14s-2.766-.27-3.682-.687C3.356 12.875 3 12.373 3 12v-.302c.271.202.58.378.904.525C4.978 12.711 6.427 13 8 13s3.022-.289 4.096-.777c.324-.147.633-.323.904-.525"),
        New("server", "Server", "Server workspace icon", "M1 2a1 1 0 0 1 1-1h12a1 1 0 0 1 1 1v4a1 1 0 0 1-1 1H2a1 1 0 0 1-1-1zm0 8a1 1 0 0 1 1-1h12a1 1 0 0 1 1 1v4a1 1 0 0 1-1 1H2a1 1 0 0 1-1-1zm3.5-5a.5.5 0 1 0 0-1 .5.5 0 0 0 0 1m0 8a.5.5 0 1 0 0-1 .5.5 0 0 0 0 1M2 2v4h12V2zm0 8v4h12v-4z"),
        New("bug", "Bug", "Bug workspace icon", "M4.355.522a.5.5 0 0 1 .623.333l.291.873A4.98 4.98 0 0 1 8 1c.961 0 1.86.27 2.625.737l.397-.882a.5.5 0 1 1 .91.412l-.43.951A5 5 0 0 1 13 6h1.5a.5.5 0 0 1 0 1H13v1h1.5a.5.5 0 0 1 0 1H13v1h1.5a.5.5 0 0 1 0 1H13a5 5 0 0 1-10 0H1.5a.5.5 0 0 1 0-1H3V9H1.5a.5.5 0 0 1 0-1H3V7H1.5a.5.5 0 0 1 0-1H3c0-1.458.626-2.77 1.624-3.684l-.291-.874a.5.5 0 0 1 .022-.92M4 7v4a4 4 0 0 0 8 0V7zm4-5a4 4 0 0 0-3.963 3.5h7.926A4 4 0 0 0 8 2"),
        New("book", "Docs", "Documentation workspace icon", "M1 2.828c.885-.37 2.154-.828 4-.828 1.846 0 3.115.458 4 .828V14c-.885-.37-2.154-.828-4-.828-1.846 0-3.115.458-4 .828zm8 0c.885-.37 2.154-.828 4-.828 1.846 0 3.115.458 4 .828V14c-.885-.37-2.154-.828-4-.828-1.846 0-3.115.458-4 .828z"),
        New("beaker", "Lab", "Lab workspace icon", "M5.5 2a.5.5 0 0 1 0-1h5a.5.5 0 0 1 0 1H10v4.5l3.613 5.781A1.75 1.75 0 0 1 12.13 15H3.87a1.75 1.75 0 0 1-1.482-2.719L6 6.5V2zm1.5 4.786-3.764 6.022A.75.75 0 0 0 3.87 14h8.26a.75.75 0 0 0 .634-1.192L9 6.786V2H7z"),
        New("rocket", "Release", "Release workspace icon", "M6.428 1.151C7.708.591 9.213.42 10.11.426c.412.003.836.033 1.25.096.567.086.988.507 1.074 1.074.063.414.093.838.096 1.25.006.897-.165 2.402-.725 3.682-.314.718-.753 1.385-1.342 1.933-.376.35-.817.664-1.337.926l.269 1.872a1 1 0 0 1-.283.855l-1.414 1.414a1 1 0 0 1-1.684-.446l-.383-1.533-1.18-1.18-1.533-.383a1 1 0 0 1-.446-1.684l1.414-1.414a1 1 0 0 1 .855-.283l1.872.269c.262-.52.576-.961.926-1.337.548-.589 1.215-1.028 1.933-1.342M9.5 4.5a1.5 1.5 0 1 0 2.121-2.121A1.5 1.5 0 0 0 9.5 4.5"),
        New("shield", "Security", "Security workspace icon", "M5.338 1.59 8 0l2.662 1.59c.456.272.957.46 1.478.554l1.82.33c.406.074.704.428.704.84v3.17c0 4.09-2.49 7.77-6.294 9.28a1 1 0 0 1-.74 0C3.826 14.254 1.336 10.574 1.336 6.484v-3.17c0-.412.298-.766.704-.84l1.82-.33a4.7 4.7 0 0 0 1.478-.554"),
        New("sparkles", "Polish", "Polish workspace icon", "M7.657 6.247c.11-.33.576-.33.686 0l.645 1.937a2.89 2.89 0 0 0 1.828 1.828l1.937.645c.33.11.33.576 0 .686l-1.937.645a2.89 2.89 0 0 0-1.828 1.828l-.645 1.937a.361.361 0 0 1-.686 0l-.645-1.937a2.89 2.89 0 0 0-1.828-1.828l-1.937-.645a.361.361 0 0 1 0-.686l1.937-.645a2.89 2.89 0 0 0 1.828-1.828zM3.794 1.148a.217.217 0 0 1 .412 0l.387 1.162c.173.518.579.924 1.097 1.097l1.162.387a.217.217 0 0 1 0 .412l-1.162.387A1.73 1.73 0 0 0 4.593 5.69l-.387 1.162a.217.217 0 0 1-.412 0L3.407 5.69A1.73 1.73 0 0 0 2.31 4.593l-1.162-.387a.217.217 0 0 1 0-.412l1.162-.387A1.73 1.73 0 0 0 3.407 2.31z")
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
