namespace ServiceLib.Enums;

public enum EKillSwitchState
{
    /// <summary>
    /// Not used
    /// </summary>
    Off,

    /// <summary>
    /// Chosen by the user, it starts together with TUN
    /// </summary>
    Waiting,

    /// <summary>
    /// The apps can only connect through the VPN, which is there
    /// </summary>
    Protecting,

    /// <summary>
    /// The VPN is gone, so the apps have no internet
    /// </summary>
    Blocking,

    /// <summary>
    /// TUN is on but the apps are not protected
    /// </summary>
    Failed,
}
