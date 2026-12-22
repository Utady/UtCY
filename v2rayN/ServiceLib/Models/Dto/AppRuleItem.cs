namespace ServiceLib.Models.Dto;

/// <summary>
/// One line of the ByPass list
/// </summary>
public class AppRuleItem(string entry, bool isUnknown = false)
{
    public string Entry { get; } = entry;

    public bool IsFolder { get; } = TunDirectProcessUtils.IsFolder(entry);

    public bool IsPath { get; } = TunDirectProcessUtils.IsPath(entry);

    public string Name { get; } = GetName(entry);

    public string Detail { get; } = TunDirectProcessUtils.IsPath(entry) ? entry
        : isUnknown ? ResUI.AppRulesUnknown
        : ResUI.AppRulesByName;

    public string? Hint => IsFolder ? ResUI.AppRulesWholeFolder : null;

    private static string GetName(string entry)
    {
        var name = entry.TrimEnd('\\', '/').Split('\\', '/').Last();
        return name.IsNullOrEmpty() ? entry : name;
    }
}
