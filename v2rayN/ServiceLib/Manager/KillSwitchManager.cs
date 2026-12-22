using System.Net;
using System.Net.NetworkInformation;
using ServiceLib.Handler.KillSwitch;

namespace ServiceLib.Manager;

/// <summary>
/// Kill Switch: the chosen apps get no internet when the VPN drops. The rules are added before TUN starts, and
/// removed when the user turns TUN or the Kill Switch off, or exits. After a crash, a forced end or a restart of
/// Windows they are still there until the VPN is back or the user lets the apps through.
/// </summary>
public class KillSwitchManager
{
    private static readonly Lazy<KillSwitchManager> _instance = new(() => new(
        Utils.IsWindows() ? new KillSwitchFirewall() : null, Utils.IsAdministrator, HasAddress, GetServerAddressesAsync, RemoveAsAdministratorAsync));

    public static KillSwitchManager Instance => _instance.Value;
    private const string _tag = "KillSwitchManager";

    private readonly IKillSwitchFirewall? _firewall;
    private readonly Func<bool> _isAdministrator;
    private readonly Func<string, bool> _hasAddress;
    private readonly Func<Config, Task<List<string>>> _getServerAddresses;
    private readonly Func<Task<bool>> _removeAsAdministrator;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private bool _isPaused;
    private bool _isExiting;
    private bool _isWatching;
    private int _changes;
    private List<string> _serverAddresses = [];
    private bool _hasRules;
    private bool _wasTunOn;

    /// <summary>
    /// The state, and the names of the apps it is about
    /// </summary>
    public event Action<EKillSwitchState, List<string>>? StateChanged;

    public EKillSwitchState State { get; private set; }

    /// <param name="getServerAddresses">Addresses of the VPN that come from the active server instead of the settings</param>
    /// <param name="removeAsAdministrator">Removes the rules when UtCY has no administrator rights</param>
    public KillSwitchManager(IKillSwitchFirewall? firewall, Func<bool> isAdministrator, Func<string, bool> hasAddress,
        Func<Config, Task<List<string>>> getServerAddresses, Func<Task<bool>> removeAsAdministrator)
    {
        _getServerAddresses = getServerAddresses;
        _removeAsAdministrator = removeAsAdministrator;
        _firewall = firewall;
        _isAdministrator = isAdministrator;
        _hasAddress = hasAddress;
    }

    /// <summary>
    /// Follows the network, so that a drop is shown at once
    /// </summary>
    public void Watch(Config config)
    {
        if (_firewall == null || _isWatching)
        {
            return;
        }
        _isWatching = true;
        NetworkChange.NetworkAddressChanged += async (_, _) =>
        {
            var change = Interlocked.Increment(ref _changes);
            await Task.Delay(500);
            if (change == _changes)
            {
                await UpdateAsync(config);
            }
        };
    }

    /// <summary>
    /// Brings the rules in line with the settings
    /// </summary>
    /// <param name="isConnecting">The VPN starts: apps that were let through are protected again</param>
    public Task<EKillSwitchState> UpdateAsync(Config config, bool isConnecting = false) => UpdateAsync(config, isConnecting, false);

    /// <summary>
    /// The user has changed the settings. Off means off, also for rules that a crash has left behind.
    /// </summary>
    public async Task ApplyAsync(Config config)
    {
        await UpdateAsync(config, false, true);
        if (!config.KillSwitchItem.Enabled && _hasRules)
        {
            await ReleaseAsync(config);
        }
    }

    private async Task<EKillSwitchState> UpdateAsync(Config config, bool isConnecting, bool isEdited)
    {
        if (_firewall == null)
        {
            return EKillSwitchState.Off;
        }
        await _lock.WaitAsync();
        try
        {
            if ((isConnecting || isEdited) && config.KillSwitchItem.Enabled)
            {
                _isPaused = false;
                _serverAddresses = await ReadServerAddresses(config);
            }
            return await Task.Run(() => Update(config, isEdited));
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task<List<string>> ReadServerAddresses(Config config)
    {
        try
        {
            return await _getServerAddresses(config);
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
            return [];
        }
    }

    private EKillSwitchState Update(Config config, bool isEdited)
    {
        var item = config.KillSwitchItem;
        var isChosen = item.Enabled && item.Apps.Count > 0;
        var isTunOn = config.TunModeItem.EnableTun;
        _wasTunOn |= isTunOn;
        var isWanted = isChosen && isTunOn && !_isPaused && !_isExiting;
        var isComplete = true;
        var rules = new List<KillSwitchRule>();
        try
        {
            var addresses = GetVpnAddresses(config.TunModeItem).Concat(_serverAddresses).ToList();
            var isUp = addresses.Any(_hasAddress);
            rules = _firewall!.GetRules();
            // Rules from before a crash: the user has not turned TUN off, so the apps wait for the VPN or for the user
            isWanted |= isChosen && rules.Count > 0 && !_wasTunOn && !_isPaused && !_isExiting;
            if (_isAdministrator())
            {
                if (isWanted)
                {
                    var programs = Protect(item, addresses, rules, isUp || isEdited);
                    rules = _firewall.GetRules();
                    isComplete = !programs.Except(rules.Select(t => t.Program), StringComparer.OrdinalIgnoreCase).Any();
                }
                else if (rules.Count > 0)
                {
                    _firewall.Clear();
                    rules = _firewall.GetRules();
                }
            }
            State = rules.Count > 0 && isComplete && _firewall.IsOn()
                ? isUp ? EKillSwitchState.Protecting : EKillSwitchState.Blocking
                : isWanted ? EKillSwitchState.Failed
                : isChosen ? EKillSwitchState.Waiting
                : EKillSwitchState.Off;
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
            State = isWanted ? EKillSwitchState.Failed : isChosen ? EKillSwitchState.Waiting : EKillSwitchState.Off;
        }
        _hasRules = rules.Count > 0;
        StateChanged?.Invoke(State, GetNames(item.Apps.Count > 0 ? item.Apps : rules.Select(t => t.Program)));
        return State;
    }

    /// <param name="canCleanUp">Rules can only be removed all at once. While the VPN is down this would let the apps out
    /// for a moment, so rules of programs that are gone wait until it is back.</param>
    private List<string> Protect(KillSwitchItem item, List<string> vpnAddresses, List<KillSwitchRule> rules, bool canCleanUp)
    {
        var programs = KillSwitchRules.GetPrograms(item.Apps);
        var addresses = KillSwitchRules.GetLocalAddresses(vpnAddresses);
        var present = rules.Select(t => t.Program).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (rules.Any(t => t.LocalAddresses != addresses)
            || (canCleanUp && present.Except(programs, StringComparer.OrdinalIgnoreCase).Any()))
        {
            _firewall!.Clear();
            present.Clear();
        }
        _firewall!.Add(programs.Where(t => !present.Contains(t)), addresses);
        return programs;
    }

    /// <summary>
    /// The user has turned the VPN off by leaving
    /// </summary>
    public async Task ReleaseOnExitAsync()
    {
        if (_firewall == null || !_isAdministrator())
        {
            return;
        }
        await _lock.WaitAsync();
        try
        {
            // Nothing may add them again while the app closes
            _isExiting = true;
            await Task.Run(_firewall.Clear);
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>
    /// Lets the apps through until the VPN starts again. Asks for administrator rights if they are missing.
    /// </summary>
    public async Task<bool> ReleaseAsync(Config config)
    {
        if (_firewall == null)
        {
            return true;
        }
        _isPaused = true;
        if (!_isAdministrator() && !await _removeAsAdministrator())
        {
            _isPaused = false;
            return false;
        }
        return await UpdateAsync(config) is not (EKillSwitchState.Blocking or EKillSwitchState.Protecting);
    }

    private static async Task<bool> RemoveAsAdministratorAsync()
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = Path.Combine(Environment.SystemDirectory, "netsh.exe"),
                Arguments = $"advfirewall firewall delete rule name=\"{KillSwitchRules.Name}\"",
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden,
            });
            if (process == null)
            {
                return false;
            }
            await process.WaitForExitAsync();
            return true;
        }
        catch (Exception ex)
        {
            // Also when the user has declined
            Logging.SaveLog(_tag, ex);
            return false;
        }
    }

    public bool IsFirewallOn()
    {
        try
        {
            return _firewall?.IsOn() == true;
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
            return false;
        }
    }

    public static List<string> GetVpnAddresses(TunModeItem tun)
    {
        var result = new List<string> { tun.IPv4Address.NullIfEmpty() ?? Global.TunIPv4Address.First() };
        if (tun.EnableIPv6Address)
        {
            result.Add(tun.IPv6Address.NullIfEmpty() ?? Global.TunIPv6Address.First());
        }
        return result;
    }

    private static async Task<List<string>> GetServerAddressesAsync(Config config)
    {
        var server = await ConfigHandler.GetDefaultServer(config);
        return server is { ConfigType: EConfigType.Custom, CoreType: ECoreType.mihomo }
            ? await CoreConfigClashService.GetTunAddresses(config, server)
            : [];
    }

    private static bool HasAddress(string address)
    {
        var ip = IPAddress.Parse(address.Split('/')[0]);
        return NetworkInterface.GetAllNetworkInterfaces()
            .Where(t => t.OperationalStatus == OperationalStatus.Up)
            .SelectMany(t => t.GetIPProperties().UnicastAddresses)
            .Any(t => t.Address.Equals(ip));
    }

    private static List<string> GetNames(IEnumerable<string> programs)
    {
        return programs.Select(t => Path.GetFileNameWithoutExtension(t.TrimEnd('\\', '/'))).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }
}
