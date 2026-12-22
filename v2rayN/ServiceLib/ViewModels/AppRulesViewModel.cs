namespace ServiceLib.ViewModels;

/// <summary>
/// ByPass: which apps skip the proxy, or which apps are the only ones to use it
/// </summary>
public partial class AppRulesViewModel : MyReactiveObject, ICloseable
{
    public event EventHandler? RequestClose;

    private readonly Dictionary<EAppRuleMode, List<string>> _entries;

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

        _entries = new()
        {
            [EAppRuleMode.Bypass] = TunDirectProcessUtils.Normalize(_config.TunModeItem.DirectProcesses),
            [EAppRuleMode.OnlySelected] = TunDirectProcessUtils.Normalize(_config.TunModeItem.ProxyProcesses),
        };
        Mode = _config.TunModeItem.AppRuleMode;
        NewName = string.Empty;

        this.WhenAnyValue(x => x.Mode).Subscribe(_ => RefreshItems());

        AddNameCmd = ReactiveCommand.Create(() =>
        {
            AddEntries(TunDirectProcessUtils.ParseText(NewName));
            NewName = string.Empty;
        });
        SaveCmd = ReactiveCommand.CreateFromTask(SaveSettingAsync);
    }

    public void AddEntries(IEnumerable<string> entries)
    {
        _entries[Mode] = TunDirectProcessUtils.Normalize([.. _entries[Mode], .. entries]);
        RefreshItems();
    }

    public void RemoveEntries(IEnumerable<string> entries)
    {
        var removed = entries.ToHashSet(StringComparer.OrdinalIgnoreCase);
        _entries[Mode] = _entries[Mode].Where(t => !removed.Contains(t)).ToList();
        RefreshItems();
    }

    private void RefreshItems()
    {
        Items.ReplaceRange(_entries[Mode].Select(t => new AppRuleItem(t)).ToList());
    }

    private async Task SaveSettingAsync()
    {
        if (NewName.IsNotEmpty())
        {
            // Typed but not added yet, it is clearly meant to be in the list
            AddEntries(TunDirectProcessUtils.ParseText(NewName));
        }
        _config.TunModeItem.AppRuleMode = Mode;
        _config.TunModeItem.DirectProcesses = _entries[EAppRuleMode.Bypass];
        _config.TunModeItem.ProxyProcesses = _entries[EAppRuleMode.OnlySelected];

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
