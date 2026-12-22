namespace ServiceLib.Models.Dto;

public enum EAppRouteKind
{
    Direct,
    Main,
    Server,
}

/// <summary>
/// One line of the ByPass list
/// </summary>
public partial class AppRuleItem(string entry, bool isUnknown = false) : ReactiveObject
{
    public string Entry { get; } = entry;

    public bool IsFolder { get; } = TunDirectProcessUtils.IsFolder(entry);

    public bool IsPath { get; } = TunDirectProcessUtils.IsPath(entry);

    public string Name { get; } = GetName(entry);

    public string Detail { get; } = TunDirectProcessUtils.IsPath(entry) ? entry
        : isUnknown ? ResUI.AppRulesUnknown
        : ResUI.AppRulesByName;

    public string? Hint => IsFolder ? ResUI.AppRulesWholeFolder : null;

    [Reactive]
    public partial EAppRouteKind RouteKind { get; set; }

    [Reactive]
    public partial string? RouteText { get; set; }

    /// <summary>
    /// The route in words, with the subscription of the server
    /// </summary>
    [Reactive]
    public partial string? RouteName { get; set; }

    /// <summary>
    /// Why the server is not used, if it is not
    /// </summary>
    [Reactive]
    public partial string? RouteNote { get; set; }

    private static string GetName(string entry)
    {
        var name = entry.TrimEnd('\\', '/').Split('\\', '/').Last();
        return name.IsNullOrEmpty() ? entry : name;
    }
}
