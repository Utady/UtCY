namespace ServiceLib.Handler;

/// <summary>
/// Apps that take the same route. Without a route they connect directly.
/// </summary>
public record AppRouteStep(List<string> Entries, AppRouteItem? Route);

/// <summary>
/// ByPass: the route of each app (direct, the main server, or a server of its own)
/// </summary>
public static class AppRouteHandler
{
    /// <summary>
    /// The routes of the active mode in the order of the rules. The first match wins, so a file comes before
    /// a name, and a name before a folder.
    /// </summary>
    public static List<AppRouteStep> GetSteps(TunModeItem item)
    {
        var usual = TunDirectProcessUtils.GetActiveItems(item, item.AppRuleMode);
        var routes = GetRoutes(item);
        var isBypass = item.AppRuleMode == EAppRuleMode.Bypass;
        if (routes.Count == 0)
        {
            return isBypass && usual.Count > 0 ? [new(usual, null)] : [];
        }

        if (!isBypass)
        {
            // A route of an app that is no longer in the list has no effect
            var selected = usual.ToHashSet(StringComparer.OrdinalIgnoreCase);
            routes = routes.Where(t => selected.Contains(t.Entry)).ToList();
        }
        var routed = routes.Select(t => t.Entry).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var others = usual.Where(t => !routed.Contains(t));
        if (!isBypass)
        {
            // These follow the normal rules and need a rule only when a folder with a server would take them
            others = others.Where(t => routes.Any(r => r.HasServer() && Covers(r.Entry, t)));
        }
        var usualRoute = isBypass ? null : new AppRouteItem { Mode = item.AppRuleMode, Entry = string.Empty };
        var all = routes.Select(t => new KeyValuePair<string, AppRouteItem?>(t.Entry, t))
            .Concat(others.Select(t => new KeyValuePair<string, AppRouteItem?>(t, usualRoute)))
            .OrderBy(t => GetRank(t.Key))
            .ThenByDescending(t => TunDirectProcessUtils.IsFolder(t.Key) ? t.Key.TrimEnd('\\', '/').Length : 0);

        var steps = new List<AppRouteStep>();
        foreach (var (entry, route) in all)
        {
            if (steps.Count > 0 && GetKey(steps[^1].Route) == GetKey(route))
            {
                steps[^1].Entries.Add(entry);
            }
            else
            {
                steps.Add(new([entry], route));
            }
        }
        return steps;
    }

    /// <summary>
    /// The inbounds where apps arrive without having asked for it: the TUN, and the local port while it is the
    /// system proxy. Only there an app can be sent out directly. An app that was set to use the local port
    /// itself has chosen the VPN. The second local port is never the system proxy.
    /// </summary>
    public static List<string> GetCapturedInbounds(Config config, IEnumerable<string?> inboundTags)
    {
        var isSystemProxy = IsSystemProxy(config.SystemProxyItem.SysProxyType);
        return inboundTags.OfType<string>()
            .Where(t => t == Global.TunTag || (isSystemProxy && t == nameof(EInboundProtocol.socks)))
            .ToList();
    }

    /// <summary>
    /// Whether the rules are different with the other type of system proxy
    /// </summary>
    public static bool DependsOnSystemProxy(TunModeItem item, ESysProxyType oldType, ESysProxyType newType)
    {
        return IsSystemProxy(oldType) != IsSystemProxy(newType)
            && (TunDirectProcessUtils.GetActiveItems(item, EAppRuleMode.OnlySelected).Count > 0
                || GetSteps(item).Exists(t => t.Route == null));
    }

    private static bool IsSystemProxy(ESysProxyType type)
    {
        return type is ESysProxyType.ForcedChange or ESysProxyType.Pac;
    }

    private static List<AppRouteItem> GetRoutes(TunModeItem item)
    {
        var result = new List<AppRouteItem>();
        foreach (var route in item.AppRoutes ?? [])
        {
            var entry = TunDirectProcessUtils.Normalize([route.Entry]).FirstOrDefault();
            if (route.Mode != item.AppRuleMode || entry == null
                || result.Any(t => t.Entry.Equals(entry, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }
            var copy = JsonUtils.DeepCopy(route);
            copy.Entry = entry;
            result.Add(copy);
        }
        return result;
    }

    private static int GetRank(string entry)
    {
        return TunDirectProcessUtils.IsFolder(entry) ? 2
            : TunDirectProcessUtils.IsPath(entry) ? 0
            : 1;
    }

    /// <summary>
    /// Whether an app of <paramref name="entry" /> can also match the less exact <paramref name="broader" />
    /// </summary>
    private static bool Covers(string broader, string entry)
    {
        if (GetRank(broader) < GetRank(entry))
        {
            return false;
        }
        if (!TunDirectProcessUtils.IsPath(entry))
        {
            // It can be in any folder
            return TunDirectProcessUtils.IsFolder(broader);
        }
        if (TunDirectProcessUtils.IsFolder(broader))
        {
            var folder = broader.Replace('/', '\\').TrimEnd('\\') + "\\";
            return entry.Replace('/', '\\').StartsWith(folder, StringComparison.OrdinalIgnoreCase);
        }
        return TunDirectProcessUtils.TrimExe(entry.Split('\\', '/').Last())
            .Equals(TunDirectProcessUtils.TrimExe(broader), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The same for apps with the same route. Also the name of the server in the proxy map of the context.
    /// </summary>
    public static string GetKey(AppRouteItem? route)
    {
        return route == null ? "direct"
            : route.HasServer() ? $"app:{route.ServerId}:{route.ServerSubId}:{route.ServerName}"
            : Global.ProxyTag;
    }

    public static AppRouteItem CreateRoute(ProfileItem server)
    {
        return new()
        {
            Entry = string.Empty,
            ServerId = server.IndexId,
            ServerName = server.Remarks,
            ServerSubId = server.Subid,
        };
    }

    /// <summary>
    /// By id, then by name in the same subscription, then by name
    /// </summary>
    public static async Task<ProfileItem?> FindServer(AppRouteItem route)
    {
        var server = await AppManager.Instance.GetProfileItem(route.ServerId ?? string.Empty);
        var name = route.ServerName;
        if (server != null || name.IsNullOrEmpty())
        {
            return server;
        }
        var sameName = await SQLiteHelper.Instance.TableAsync<ProfileItem>().Where(t => t.Remarks == name).ToListAsync();
        return sameName.FirstOrDefault(t => t.Subid == route.ServerSubId) ?? sameName.FirstOrDefault();
    }

    /// <summary>
    /// Points the routes to the new servers after a subscription was updated
    /// </summary>
    /// <returns>True when something has changed</returns>
    public static bool ReplaceServers(TunModeItem item, IEnumerable<ProfileItem> oldServers, Func<ProfileItem, ProfileItem?> findNew)
    {
        var old = oldServers.ToDictionary(t => t.IndexId);
        var changed = false;
        foreach (var route in item.AppRoutes ?? [])
        {
            if (!old.TryGetValue(route.ServerId ?? string.Empty, out var oldServer) || findNew(oldServer) is not { } server)
            {
                continue;
            }
            route.ServerId = server.IndexId;
            route.ServerName = server.Remarks;
            route.ServerSubId = server.Subid;
            changed = true;
        }
        return changed;
    }
}
