namespace ServiceLib.Models.Dto;

/// <summary>
/// A pasted subscription link and the name it gets
/// </summary>
/// <param name="savedIn">Names of the subscriptions that have this link already, or null</param>
public class SubLinkItem(string url, string? savedIn = null)
{
    public string Url { get; } = url;

    public bool IsSaved { get; } = savedIn != null;

    public string SavedNote { get; } = savedIn == null ? string.Empty : string.Format(ResUI.MsgSubExists, savedIn);

    /// <summary>
    /// Optional. Starts with the name the link brings itself.
    /// </summary>
    public string Name { get; set; } = SubscriptionHandler.GetLinkName(url) ?? string.Empty;
}
