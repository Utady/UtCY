namespace ServiceLib.Enums;

public enum EAppRuleMode
{
    /// <summary>
    /// The selected apps connect directly, everything else uses the proxy
    /// </summary>
    Bypass = 0,

    /// <summary>
    /// Only the selected apps use the proxy, everything else connects directly
    /// </summary>
    OnlySelected = 1,
}
