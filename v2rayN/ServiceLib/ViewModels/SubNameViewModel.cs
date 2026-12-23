namespace ServiceLib.ViewModels;

/// <summary>
/// Asks for the names of pasted subscription links before they are added
/// </summary>
public class SubNameViewModel : MyReactiveObject, ICloseable
{
    public event EventHandler? RequestClose;

    public List<SubLinkItem> Items { get; }

    public ReactiveCommand<RxVoid, RxVoid> SaveCmd { get; }

    public SubNameViewModel(IEnumerable<SubLinkItem> links)
    {
        _config = AppManager.Instance.Config;
        Items = links.ToList();
        SaveCmd = ReactiveCommand.Create(() => RequestClose?.Invoke(this, EventArgs.Empty));
    }
}
