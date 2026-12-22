namespace v2rayN.Views;

public partial class SubNameWindow
{
    public SubNameWindow()
    {
        InitializeComponent();

        this.WhenActivated(disposables =>
        {
            this.OneWayBind(ViewModel, vm => vm.Items, v => v.lstLinks.ItemsSource).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.SaveCmd, v => v.btnSave).DisposeWith(disposables);
        });
        WindowsUtils.SetDarkBorder(this, AppManager.Instance.Config.UiItem.CurrentTheme);

        // The first name can be typed at once
        ContentRendered += (_, _) =>
        {
            Activate();
            lstLinks.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        };
    }

    /// <summary>
    /// As high as the number of links needs, not the size of the last time
    /// </summary>
    protected override void OnLoaded(object? sender, RoutedEventArgs e)
    {
    }
}
