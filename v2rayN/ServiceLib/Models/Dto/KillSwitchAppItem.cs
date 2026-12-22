namespace ServiceLib.Models.Dto;

/// <summary>
/// One line of the Kill Switch list
/// </summary>
/// <param name="Entry">Full path, a folder ends with a backslash</param>
/// <param name="Note">Why the Kill Switch does not help this app, if it does not</param>
public sealed record KillSwitchAppItem(string Entry, string? Note)
{
    public bool IsFolder { get; } = TunDirectProcessUtils.IsFolder(Entry);

    public string Name { get; } = Entry.TrimEnd('\\', '/').Split('\\', '/').Last();
}
