using System.Net;
using System.Numerics;
using System.Text.RegularExpressions;

namespace ServiceLib.Handler.KillSwitch;

/// <summary>
/// What the Kill Switch blocks: for each chosen program every connection to the internet that does not leave
/// through the VPN. The rule does not have to notice that the VPN is gone, it is simply true all the time.
/// </summary>
public static class KillSwitchRules
{
    /// <summary>
    /// All rules have this one name, so one command removes them. The uninstaller and the README use it too.
    /// </summary>
    public const string Name = "UtCY Kill Switch";

    private const int MaxFilesOfFolder = 500;

    /// <summary>
    /// The internet. Not in it: this computer, the local network and multicast.
    /// </summary>
    public const string Internet = "1.0.0.0-9.255.255.255,11.0.0.0-100.63.255.255,100.128.0.0-126.255.255.255,"
        + "128.0.0.0-169.253.255.255,169.255.0.0-172.15.255.255,172.32.0.0-192.167.255.255,192.169.0.0-223.255.255.255,"
        + "64:ff9b::/96,2000::/3";

    // app-1.0.9001, Name_2.24.4.0_x64__publisher
    private static readonly Regex _version = new(@"\d+(\.\d+)+", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture);

    /// <summary>
    /// Every own address of this computer except the ones of the VPN
    /// </summary>
    public static string GetLocalAddresses(IEnumerable<string> vpnAddresses)
    {
        var vpn = vpnAddresses.Select(t => IPAddress.Parse(t.Split('/')[0])).ToList();
        return string.Join(",", Without(32, vpn).Concat(Without(128, vpn)));
    }

    private static IEnumerable<string> Without(int bits, List<IPAddress> addresses)
    {
        var last = (BigInteger.One << bits) - 1;
        var start = BigInteger.Zero;
        foreach (var value in addresses.Where(t => t.GetAddressBytes().Length * 8 == bits)
            .Select(t => new BigInteger(t.GetAddressBytes(), true, true)).Distinct().Order())
        {
            if (value > start)
            {
                yield return $"{ToAddress(start, bits)}-{ToAddress(value - 1, bits)}";
            }
            start = value + 1;
        }
        if (start <= last)
        {
            yield return $"{ToAddress(start, bits)}-{ToAddress(last, bits)}";
        }
    }

    private static IPAddress ToAddress(BigInteger value, int bits)
    {
        var bytes = new byte[bits / 8];
        var number = value.ToByteArray(true, true);
        number.CopyTo(bytes, bytes.Length - number.Length);
        return new IPAddress(bytes);
    }

    /// <summary>
    /// The programs behind the chosen files and folders. A firewall rule needs the full path of each one.
    /// </summary>
    public static List<string> GetPrograms(IEnumerable<string> entries)
    {
        var result = new List<string>();
        foreach (var entry in entries)
        {
            try
            {
                result.AddRange(TunDirectProcessUtils.IsFolder(entry) ? GetFiles(entry) : GetVersions(entry));
            }
            catch (Exception ex)
            {
                Logging.SaveLog(nameof(KillSwitchRules), ex);
            }
        }
        return result.Where(CanBlock).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>
    /// Without Windows and UtCY itself there would be no way back to the VPN.
    /// </summary>
    public static bool CanBlock(string path)
    {
        return Path.IsPathFullyQualified(path)
            && !IsIn(path, Utils.GetBaseDirectory())
            && !IsIn(path, Utils.GetBinPath(""))
            && !IsIn(path, Environment.GetFolderPath(Environment.SpecialFolder.Windows));
    }

    public static bool IsIn(string path, string folder)
    {
        folder = folder.TrimEnd('\\', '/');
        return folder.Length > 0 && $"{Path.GetFullPath(path).TrimEnd('\\', '/')}\\".StartsWith($"{folder}\\", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Whether ByPass sends the app past the VPN, so there is nothing to protect
    /// </summary>
    public static bool IsDirect(string app, TunModeItem tun)
    {
        return tun.AppRuleMode == EAppRuleMode.Bypass
            ? (tun.DirectProcesses ?? []).Any(t => Covers(t, app))
            : !(tun.ProxyProcesses ?? []).Any(t => Covers(t, app));
    }

    private static bool Covers(string rule, string app)
    {
        if (!TunDirectProcessUtils.IsPath(rule))
        {
            return TunDirectProcessUtils.TrimExe(rule).Equals(TunDirectProcessUtils.TrimExe(Path.GetFileName(app)), StringComparison.OrdinalIgnoreCase);
        }
        return TunDirectProcessUtils.IsFolder(rule) ? IsIn(app, rule) : rule.Equals(app, StringComparison.OrdinalIgnoreCase);
    }

    private static IEnumerable<string> GetFiles(string folder)
    {
        return Directory.EnumerateFiles(folder, "*.exe", new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            MaxRecursionDepth = 8,
        }).Take(MaxFilesOfFolder);
    }

    /// <summary>
    /// Some apps get a new folder with every update, such as ...\app-1.0.9001\Discord.exe and all Store apps.
    /// </summary>
    private static List<string> GetVersions(string file)
    {
        var result = new List<string> { file };
        var parts = file.Split('\\');
        var index = Array.FindLastIndex(parts, parts.Length - 2, t => _version.IsMatch(t));
        if (index < 1)
        {
            return result;
        }
        var parent = string.Join('\\', parts[..index]) + "\\";
        var pattern = $"^{string.Join(_version.ToString(), _version.Split(parts[index]).Select(Regex.Escape))}$";
        try
        {
            result.AddRange(Directory.EnumerateDirectories(parent)
                .Where(t => Regex.IsMatch(Path.GetFileName(t), pattern, RegexOptions.IgnoreCase))
                .Select(t => Path.Combine([t, .. parts[(index + 1)..]]))
                .Where(File.Exists));
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            // The folder of the Store apps can only be read as administrator
        }
        return result;
    }
}
