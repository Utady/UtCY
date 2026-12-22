using MaterialDesignThemes.Wpf;

namespace v2rayN.Views;

public partial class KillSwitchWindow
{
    public KillSwitchWindow()
    {
        InitializeComponent();

        btnInstalled.Click += (_, _) => Pick(ServiceLib.Resx.ResUI.AppRulesInstalled, InstalledAppsScanner.Scan);
        btnRunning.Click += (_, _) => Pick(ServiceLib.Resx.ResUI.AppRulesRunning, InstalledAppsScanner.ScanRunning);
        btnFile.Click += BtnFile_Click;
        btnFolder.Click += BtnFolder_Click;
        lstApps.PreviewKeyDown += LstApps_PreviewKeyDown;

        this.WhenActivated(disposables =>
        {
            this.OneWayBind(ViewModel, vm => vm.Items, v => v.lstApps.ItemsSource).DisposeWith(disposables);
            this.Bind(ViewModel, vm => vm.Enabled, v => v.togEnabled.IsChecked).DisposeWith(disposables);
            this.OneWayBind(ViewModel, vm => vm.StateText, v => v.txtState.Text).DisposeWith(disposables);
            this.OneWayBind(ViewModel, vm => vm.Message, v => v.txtMessage.Text).DisposeWith(disposables);
            this.OneWayBind(ViewModel, vm => vm.Message, v => v.txtMessage.Visibility,
                text => text.IsNullOrEmpty() ? Visibility.Collapsed : Visibility.Visible).DisposeWith(disposables);
            this.WhenAnyValue(v => v.ViewModel.State).Subscribe(state =>
            {
                ShowState(icoState, state);
                // The switch shows it already
                txtState.Visibility = state == EKillSwitchState.Off ? Visibility.Collapsed : Visibility.Visible;
            }).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.SaveCmd, v => v.btnSave).DisposeWith(disposables);
        });
        WindowsUtils.SetDarkBorder(this, AppManager.Instance.Config.UiItem.CurrentTheme);
    }

    /// <summary>
    /// The state as a shield, here and in the menu of the main window
    /// </summary>
    public static void ShowState(PackIcon icon, EKillSwitchState state)
    {
        icon.Kind = state switch
        {
            EKillSwitchState.Waiting => PackIconKind.ShieldOutline,
            EKillSwitchState.Protecting => PackIconKind.ShieldCheck,
            EKillSwitchState.Blocking => PackIconKind.ShieldLock,
            EKillSwitchState.Failed => PackIconKind.ShieldAlert,
            _ => PackIconKind.ShieldOffOutline,
        };
        icon.SetResourceReference(ForegroundProperty, state switch
        {
            EKillSwitchState.Protecting => "Ut.Good",
            EKillSwitchState.Blocking or EKillSwitchState.Failed => "Ut.Failed",
            _ => "Ut.TextMuted",
        });
    }

    private void Pick(string title, Func<List<InstalledAppsScanner.InstalledApp>> scan)
    {
        var picker = new AppPickerWindow(title, scan) { Owner = this };
        if (picker.ShowDialog() == true)
        {
            ViewModel?.AddEntries(picker.SelectedPaths);
        }
    }

    private void BtnFile_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Multiselect = true,
            Filter = "*.exe|*.exe",
            DereferenceLinks = true,
        };
        if (dialog.ShowDialog(this) == true)
        {
            ViewModel?.AddEntries(dialog.FileNames);
        }
    }

    private void BtnFolder_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { Multiselect = true };
        if (dialog.ShowDialog(this) == true)
        {
            ViewModel?.AddEntries(dialog.FolderNames.Select(f => f.TrimEnd('\\') + "\\"));
        }
    }

    private void BtnRemove_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is KillSwitchAppItem item)
        {
            ViewModel?.RemoveEntries([item.Entry]);
        }
    }

    private void LstApps_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Delete)
        {
            e.Handled = true;
            ViewModel?.RemoveEntries(lstApps.SelectedItems.Cast<KillSwitchAppItem>().Select(t => t.Entry).ToList());
        }
    }
}
