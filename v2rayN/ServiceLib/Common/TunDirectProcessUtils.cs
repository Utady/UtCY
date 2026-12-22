using System.Text;
using System.Text.RegularExpressions;

namespace ServiceLib.Common;

/// <summary>
/// Helpers for the per-app rules (ByPass).
/// An entry can be an exe name (game.exe / game), a full exe path, or a folder (every exe inside it).
/// </summary>
public static class TunDirectProcessUtils
{
    // ...\WindowsApps\<name>_<version>_<arch>_<resource>_<publisher>\...\app.exe
    private static readonly Regex _storeAppExe = new(
        @"[\\/]WindowsApps[\\/][^\\/]+_\d+(\.\d+)+_[^\\/]*[\\/](?:.*[\\/])?(?<exe>[^\\/]+\.exe)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static List<string> Normalize(IEnumerable<string>? items)
    {
        var result = new List<string>();
        if (items == null)
        {
            return result;
        }
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in items)
        {
            var item = raw?.Trim().Trim('"').Trim();
            if (string.IsNullOrEmpty(item) || item.StartsWith('#'))
            {
                continue;
            }
            item = StoreAppToExeName(item);
            if (seen.Add(item))
            {
                result.Add(item);
            }
        }
        return result;
    }

    /// <summary>
    /// The install folder of a Microsoft Store app contains its version, so a full path stops
    /// matching after the app updates. Such paths are reduced to the exe name.
    /// </summary>
    private static string StoreAppToExeName(string item)
    {
        var match = _storeAppExe.Match(item);
        return match.Success ? match.Groups["exe"].Value : item;
    }

    public static List<string> ParseText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }
        // Split on new lines only: paths may contain commas
        return Normalize(text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries));
    }

    public static bool IsPath(string item)
    {
        return item.Contains('\\') || item.Contains('/');
    }

    public static bool IsFolder(string item)
    {
        if (!IsPath(item))
        {
            return false;
        }
        if (item.EndsWith('\\') || item.EndsWith('/'))
        {
            return true;
        }
        try
        {
            return Directory.Exists(item);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Builds case-insensitive sing-box process_path_regex patterns (Go RE2 syntax).
    /// </summary>
    public static List<string> ToSingboxRegex(IEnumerable<string>? items)
    {
        var result = new List<string>();
        foreach (var item in Normalize(items))
        {
            if (!IsPath(item))
            {
                // exe name: match the file name of any path, ".exe" optional
                result.Add($@"(?i)(^|[\\/]){Escape(TrimExe(item))}(\.exe)?$");
                continue;
            }

            var path = Utils.IsWindows() ? item.Replace('/', '\\') : item;
            var sep = Utils.IsWindows() ? @"\\" : "/";
            if (IsFolder(item))
            {
                path = path.TrimEnd('\\', '/');
                result.Add($"(?i)^{Escape(path)}{sep}");
            }
            else
            {
                result.Add($"(?i)^{Escape(path)}$");
            }
        }
        return result;
    }

    /// <summary>
    /// Entries for the "process" field of an Xray rule. Xray compares with the exact case of the file on
    /// the disk, so the real spelling is looked up and the usual ones are added. A folder ends with a slash.
    /// </summary>
    public static List<string> ToXrayProcess(IEnumerable<string>? items)
    {
        var result = new List<string>();
        ILookup<string, string>? running = null;
        foreach (var item in Normalize(items))
        {
            if (IsPath(item))
            {
                foreach (var path in new[] { item, GetDiskSpelling(item) })
                {
                    var entry = path.Replace('\\', '/');
                    result.Add(IsFolder(item) ? entry.TrimEnd('/') + "/" : entry);
                }
                continue;
            }

            var lower = item.ToLowerInvariant();
            result.AddRange([item, lower, char.ToUpperInvariant(lower[0]) + lower[1..], item.ToUpperInvariant()]);
            running ??= GetRunningNames().ToLookup(t => t, StringComparer.OrdinalIgnoreCase);
            result.AddRange(running[TrimExe(item)].Select(t => t + ".exe"));
        }
        return result.Distinct().ToList();
    }

    /// <summary>
    /// The path as it is spelled on the disk. Parts that cannot be found stay as they are.
    /// </summary>
    public static string GetDiskSpelling(string path)
    {
        try
        {
            var root = Path.GetPathRoot(path);
            if (!Utils.IsWindows() || !Path.IsPathFullyQualified(path) || root.IsNullOrEmpty())
            {
                return path;
            }
            var result = root.Replace('/', '\\').ToUpperInvariant();
            foreach (var part in path[root.Length..].Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries))
            {
                result = Path.Combine(result, FindOnDisk(result, part) ?? part);
            }
            return result;
        }
        catch
        {
            return path;
        }
    }

    private static string? FindOnDisk(string folder, string name)
    {
        try
        {
            return Path.GetFileName(Directory.EnumerateFileSystemEntries(folder, name).FirstOrDefault());
        }
        catch
        {
            // Not there, or not allowed to list this folder
            return null;
        }
    }

    private static List<string> GetRunningNames()
    {
        var names = new List<string>();
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    names.Add(process.ProcessName);
                }
                catch
                {
                    // It has just exited
                }
            }
        }
        return names.Distinct().ToList();
    }

    public static string TrimExe(string name)
    {
        return name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
    }

    /// <summary>
    /// The list of the active mode. Empty when there is nothing to do. "Only selected apps" without any
    /// app also counts as nothing to do, so that a forgotten list never takes everything off the proxy.
    /// </summary>
    public static List<string> GetActiveItems(TunModeItem item, EAppRuleMode mode)
    {
        if (item.AppRuleMode != mode)
        {
            return [];
        }
        return Normalize(mode == EAppRuleMode.OnlySelected ? item.ProxyProcesses : item.DirectProcesses);
    }

    /// <summary>
    /// "Only selected apps": this program must keep reaching its own local port (delay test,
    /// subscriptions through the proxy), and so must the core that owns the TUN when it
    /// forwards to another core.
    /// </summary>
    public static List<string> GetOnlySelectedItems(TunModeItem item, bool isBehindTunCore)
    {
        var items = GetActiveItems(item, EAppRuleMode.OnlySelected);
        if (items.Count == 0)
        {
            return items;
        }
        var self = Path.GetFileName(Utils.GetExePath());
        if (self.IsNotEmpty())
        {
            items.Add(self);
        }
        if (isBehindTunCore)
        {
            items.Add(Utils.GetExeName("sing-box"));
        }
        return Normalize(items);
    }

    private static string Escape(string text)
    {
        const string special = @"\.+*?()|[]{}^$";
        var sb = new StringBuilder(text.Length + 8);
        foreach (var c in text)
        {
            if (special.Contains(c))
            {
                sb.Append('\\');
            }
            sb.Append(c);
        }
        return sb.ToString();
    }
}
