namespace ServiceLib.ViewModels;

/// <summary>
/// ByPass: which apps skip the proxy, or which apps are the only ones to use it, and the server of each app
/// </summary>
public partial class AppRulesViewModel : MyReactiveObject, ICloseable
{
    public event EventHandler? RequestClose;

    /// <summary>
    /// Without a route it is the usual one of the mode
    /// </summary>
    private sealed record AppEntry(string Entry, AppRouteItem? Route);

    private sealed record ServerState(ProfileItem? Server, string Name, string? Note);

    private readonly Dictionary<EAppRuleMode, List<AppEntry>> _entries;
    private readonly Dictionary<string, ServerState> _servers = [];
    private Dictionary<string, string>? _knownNames;

    public BulkObservableCollection<AppRuleItem> Items { get; } = [];

    [Reactive]
    public partial EAppRuleMode Mode { get; set; }

    [Reactive]
    public partial string NewName { get; set; }

    public ReactiveCommand<RxVoid, RxVoid> AddNameCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> SaveCmd { get; }

    public AppRulesViewModel()
    {
        _config = AppManager.Instance.Config;

        var tun = _config.TunModeItem;
        _entries = new()
        {
            [EAppRuleMode.Bypass] = Merge(GetRoutes(EAppRuleMode.Bypass)
                .Concat(ToEntries(tun.DirectProcesses))
                .OrderBy(t => t.Route != null)),
            [EAppRuleMode.OnlySelected] = Merge(ToEntries(tun.ProxyProcesses)
                .Select(t => GetRoutes(EAppRuleMode.OnlySelected).FirstOrDefault(r => IsSame(r.Entry, t.Entry)) ?? t)),
        };
        Mode = tun.AppRuleMode;
        NewName = string.Empty;

        this.WhenAnyValue(x => x.Mode).Subscribe(_ => RefreshItems());

        AddNameCmd = ReactiveCommand.Create(() =>
        {
            AddEntries(TunDirectProcessUtils.ParseText(NewName));
            NewName = string.Empty;
        });
        SaveCmd = ReactiveCommand.CreateFromTask(SaveSettingAsync);
    }

    private IEnumerable<AppEntry> GetRoutes(EAppRuleMode mode)
    {
        return (_config.TunModeItem.AppRoutes ?? [])
            .Where(t => t.Mode == mode && (mode == EAppRuleMode.Bypass || t.HasServer()))
            .Select(t => new AppEntry(t.Entry, JsonUtils.DeepCopy(t)));
    }

    private static IEnumerable<AppEntry> ToEntries(IEnumerable<string>? entries)
    {
        return TunDirectProcessUtils.Normalize(entries).Select(t => new AppEntry(t, null));
    }

    private static bool IsSame(string entry, string other)
    {
        return entry.Equals(other, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The spelling is cleaned up, and an app that is there already keeps its route
    /// </summary>
    private static List<AppEntry> Merge(IEnumerable<AppEntry> entries)
    {
        var result = new List<AppEntry>();
        foreach (var item in entries)
        {
            var entry = TunDirectProcessUtils.Normalize([item.Entry]).FirstOrDefault();
            if (entry != null && !result.Any(t => IsSame(t.Entry, entry)))
            {
                result.Add(item with { Entry = entry });
            }
        }
        return result;
    }

    public void AddEntries(IEnumerable<string> entries)
    {
        _entries[Mode] = Merge([.. _entries[Mode], .. entries.Select(t => new AppEntry(GetRealSpelling(t), null))]);
        RefreshItems();
    }

    /// <summary>
    /// File names of the apps on this computer. Xray tells upper and lower case apart, so typed names
    /// take the spelling of the real file.
    /// </summary>
    public void SetKnownNames(IEnumerable<string> fileNames)
    {
        _knownNames = new(StringComparer.OrdinalIgnoreCase);
        foreach (var name in fileNames)
        {
            _knownNames.TryAdd(TunDirectProcessUtils.TrimExe(name), name);
        }
        foreach (var mode in _entries.Keys.ToList())
        {
            _entries[mode] = Merge(_entries[mode].Select(t => t with { Entry = GetRealSpelling(t.Entry) }));
        }
        RefreshItems();
    }

    private string GetRealSpelling(string entry)
    {
        return TunDirectProcessUtils.IsPath(entry)
            ? entry
            : _knownNames?.GetValueOrDefault(TunDirectProcessUtils.TrimExe(entry)) ?? entry;
    }

    private bool IsUnknown(string entry)
    {
        return _knownNames != null
            && !TunDirectProcessUtils.IsPath(entry)
            && !_knownNames.ContainsKey(TunDirectProcessUtils.TrimExe(entry));
    }

    public void RemoveEntries(IEnumerable<string> entries)
    {
        var removed = entries.ToHashSet(StringComparer.OrdinalIgnoreCase);
        _entries[Mode] = _entries[Mode].Where(t => !removed.Contains(t.Entry)).ToList();
        RefreshItems();
    }

    private void RefreshItems()
    {
        Items.ReplaceRange(_entries[Mode].Select(t => new AppRuleItem(t.Entry, IsUnknown(t.Entry))).ToList());
        ShowRoutes();
    }

    #region Routes

    /// <summary>
    /// The servers that apps already have, to choose them again without searching
    /// </summary>
    public List<(AppRouteItem Route, string Name)> GetUsedServers()
    {
        return _entries.Values.SelectMany(t => t)
            .Where(t => t.Route?.HasServer() == true)
            .GroupBy(t => AppRouteHandler.GetKey(t.Route))
            .Select(t => (Route: t.First().Route!, State: _servers.GetValueOrDefault(t.Key)))
            .Where(t => t.State?.Server != null)
            .Select(t => (t.Route, t.State!.Name))
            .OrderBy(t => t.Name)
            .ToList();
    }

    /// <param name="entries">Entries of the current mode</param>
    /// <param name="route">Null: the usual route of the mode</param>
    public void SetRoute(IEnumerable<string> entries, AppRouteItem? route)
    {
        var changed = entries.ToHashSet(StringComparer.OrdinalIgnoreCase);
        _entries[Mode] = _entries[Mode].Select(t => changed.Contains(t.Entry) ? t with { Route = route } : t).ToList();
        ShowRoutes();
    }

    public async Task ChooseServerAsync(IEnumerable<string> entries)
    {
        var selectViewModel = new ProfilesSelectViewModel();
        selectViewModel.SetConfigTypeFilter([EConfigType.Custom], exclude: true);
        if (await AppManager.Instance.WindowDialog.ShowDialogAsync(selectViewModel) != true
            || await selectViewModel.GetProfileItem() is not { } server)
        {
            return;
        }
        SetRoute(entries, AppRouteHandler.CreateRoute(server));
        await LoadServersAsync();
    }

    /// <summary>
    /// Looks up the chosen servers: they can have a new name or id, be gone, or not work with the core
    /// </summary>
    public async Task LoadServersAsync()
    {
        var subs = (await AppManager.Instance.SubItems() ?? []).ToDictionary(t => t.Id, t => t.Remarks);
        var main = await AppManager.Instance.GetProfileItem(_config.IndexId);
        var mainCore = main != null && AppManager.Instance.GetCoreType(main, main.ConfigType) == ECoreType.sing_box
            ? ECoreType.sing_box
            : ECoreType.Xray;
        var tunCore = _config.TunModeItem.EnableLegacyProtect ? ECoreType.sing_box : mainCore;

        foreach (var mode in _entries.Keys.ToList())
        {
            var entries = new List<AppEntry>();
            foreach (var item in _entries[mode].ToList())
            {
                if (item.Route?.HasServer() != true)
                {
                    entries.Add(item);
                    continue;
                }
                var server = await AppRouteHandler.FindServer(item.Route);
                var route = server == null ? item.Route : AppRouteHandler.CreateRoute(server);
                entries.Add(item with { Route = route });

                var name = route.ServerName ?? string.Empty;
                var sub = subs.GetValueOrDefault(route.ServerSubId ?? string.Empty);
                var note = server == null ? ResUI.AppRouteMissing
                    : !CanUse(server, _config.TunModeItem.EnableTun ? tunCore : mainCore) ? ResUI.AppRouteUnsupported
                    : !CanUse(server, tunCore) ? ResUI.AppRouteNotInTun
                    : null;
                _servers[AppRouteHandler.GetKey(route)] = new(server, sub.IsNullOrEmpty() ? name : $"{name} ({sub})", note);
            }
            _entries[mode] = entries;
        }
        ShowRoutes();
    }

    private static bool CanUse(ProfileItem server, ECoreType coreType)
    {
        return NodeValidator.Validate(server, coreType).Success;
    }

    private void ShowRoutes()
    {
        var isBypass = Mode == EAppRuleMode.Bypass;
        foreach (var (item, entry) in Items.Zip(_entries[Mode]))
        {
            var route = entry.Route;
            var state = route?.HasServer() == true ? _servers.GetValueOrDefault(AppRouteHandler.GetKey(route)) : null;
            item.RouteKind = route?.HasServer() == true ? EAppRouteKind.Server
                : route == null && isBypass ? EAppRouteKind.Direct
                : EAppRouteKind.Main;
            item.RouteText = item.RouteKind switch
            {
                EAppRouteKind.Direct => ResUI.AppRouteDirect,
                EAppRouteKind.Main => ResUI.AppRouteMain,
                _ => route!.ServerName,
            };
            item.RouteName = string.Format(ResUI.AppRouteName, state?.Name ?? item.RouteText);
            item.RouteNote = state?.Note;
        }
    }

    #endregion Routes

    private async Task SaveSettingAsync()
    {
        if (NewName.IsNotEmpty())
        {
            // Typed but not added yet, it is clearly meant to be in the list
            AddEntries(TunDirectProcessUtils.ParseText(NewName));
        }
        var tun = _config.TunModeItem;
        tun.AppRuleMode = Mode;
        tun.DirectProcesses = _entries[EAppRuleMode.Bypass].Where(t => t.Route == null).Select(t => t.Entry).ToList();
        tun.ProxyProcesses = _entries[EAppRuleMode.OnlySelected].Select(t => t.Entry).ToList();
        var routes = _entries.SelectMany(mode => mode.Value.Where(t => t.Route != null).Select(t => new AppRouteItem
        {
            Mode = mode.Key,
            Entry = t.Entry,
            ServerId = t.Route!.ServerId,
            ServerName = t.Route.ServerName,
            ServerSubId = t.Route.ServerSubId,
        })).ToList();
        tun.AppRoutes = routes.Count > 0 ? routes : null;

        if (await ConfigHandler.SaveConfig(_config) == 0)
        {
            RequestClose?.Invoke(this, EventArgs.Empty);
        }
        else
        {
            NoticeManager.Instance.Enqueue(ResUI.OperationFailed);
        }
    }
}
