using ServiceLib.Handler.KillSwitch;

namespace ServiceLib.ViewModels;

/// <summary>
/// Kill Switch: the apps that get no internet when the VPN drops
/// </summary>
public partial class KillSwitchViewModel : MyReactiveObject, ICloseable
{
    public event EventHandler? RequestClose;

    public BulkObservableCollection<KillSwitchAppItem> Items { get; } = [];

    [Reactive]
    public partial bool Enabled { get; set; }

    /// <summary>
    /// What is missing before it can be saved
    /// </summary>
    [Reactive]
    public partial string Message { get; set; }

    [Reactive]
    public partial EKillSwitchState State { get; set; }

    [Reactive]
    public partial string StateText { get; set; }

    public ReactiveCommand<RxVoid, RxVoid> SaveCmd { get; }

    public KillSwitchViewModel()
    {
        _config = AppManager.Instance.Config;

        Enabled = _config.KillSwitchItem.Enabled;
        Message = string.Empty;
        ShowItems(_config.KillSwitchItem.Apps);
        State = KillSwitchManager.Instance.State;
        StateText = GetStateText(State, []);

        this.WhenAnyValue(x => x.Enabled).Subscribe(_ => Message = string.Empty);
        SaveCmd = ReactiveCommand.CreateFromTask(SaveSettingAsync);
    }

    public static string GetStateText(EKillSwitchState state, List<string> names)
    {
        const int shown = 3;
        var apps = string.Join(", ", names.Take(shown)) + (names.Count > shown ? $" +{names.Count - shown}" : "");
        return state switch
        {
            EKillSwitchState.Waiting => ResUI.KillSwitchWaiting,
            EKillSwitchState.Protecting => ResUI.KillSwitchProtecting,
            EKillSwitchState.Blocking => apps.Length > 0 ? $"{ResUI.KillSwitchBlocking} {apps}" : ResUI.KillSwitchBlocking.TrimEnd(':', '：'),
            EKillSwitchState.Failed => KillSwitchManager.Instance.IsFirewallOn() ? ResUI.KillSwitchFailed : ResUI.KillSwitchFirewallOff,
            _ => ResUI.KillSwitchOff,
        };
    }

    public void AddEntries(IEnumerable<string> entries)
    {
        var added = entries.Select(t => t.Trim()).Where(t => t.Length > 0).ToLookup(KillSwitchRules.CanBlock);
        ShowItems(Items.Select(t => t.Entry).Concat(added[true]));
        Message = added[false].Any() ? ResUI.KillSwitchCannotAdd : string.Empty;
        if (added[true].Any())
        {
            // Nobody fills the list to leave it off
            Enabled = true;
        }
    }

    public void RemoveEntries(IEnumerable<string> entries)
    {
        var removed = entries.ToHashSet(StringComparer.OrdinalIgnoreCase);
        ShowItems(Items.Select(t => t.Entry).Where(t => !removed.Contains(t)));
    }

    private void ShowItems(IEnumerable<string> entries)
    {
        Items.ReplaceRange(entries.Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(t => new KillSwitchAppItem(t, KillSwitchRules.IsDirect(t, _config.TunModeItem) ? ResUI.KillSwitchDirect : null))
            .ToList());
    }

    private async Task SaveSettingAsync()
    {
        if (Enabled && Items.Count == 0)
        {
            Message = ResUI.KillSwitchNoApps;
            return;
        }
        _config.KillSwitchItem.Enabled = Enabled;
        _config.KillSwitchItem.Apps = Items.Select(t => t.Entry).ToList();
        if (await ConfigHandler.SaveConfig(_config) != 0)
        {
            Message = ResUI.OperationFailed;
            return;
        }
        await KillSwitchManager.Instance.ApplyAsync(_config);
        RequestClose?.Invoke(this, EventArgs.Empty);
    }
}
