namespace ServiceLib.Models.Dto;

/// <summary>
/// A pasted subscription link and the name it gets
/// </summary>
public class SubLinkItem(string url)
{
    public string Url { get; } = url;

    /// <summary>
    /// Optional. Starts with the name the link brings itself.
    /// </summary>
    public string Name { get; set; } = SubscriptionHandler.GetLinkName(url) ?? string.Empty;
}
