using System.Windows.Controls;
using MaterialDesignThemes.Wpf;

namespace v2rayN.Views;

public partial class AppRulesWindow
{
    public AppRulesWindow()
    {
        InitializeComponent();

        rdoBypass.Checked += (_, _) => SetMode(EAppRuleMode.Bypass);
        rdoOnly.Checked += (_, _) => SetMode(EAppRuleMode.OnlySelected);
        btnInstalled.Click += (_, _) => Pick(ServiceLib.Resx.ResUI.AppRulesInstalled, InstalledAppsScanner.Scan);
        btnRunning.Click += (_, _) => Pick(ServiceLib.Resx.ResUI.AppRulesRunning, InstalledAppsScanner.ScanRunning);
        btnFile.Click += BtnFile_Click;
        btnFolder.Click += BtnFolder_Click;
        txtName.PreviewKeyDown += TxtName_PreviewKeyDown;
        lstApps.PreviewKeyDown += LstApps_PreviewKeyDown;

        this.WhenActivated(disposables =>
        {
            this.OneWayBind(ViewModel, vm => vm.Items, v => v.lstApps.ItemsSource).DisposeWith(disposables);
            this.OneWayBind(ViewModel, vm => vm.Mode, v => v.rdoBypass.IsChecked, mode => (bool?)(mode == EAppRuleMode.Bypass)).DisposeWith(disposables);
            this.OneWayBind(ViewModel, vm => vm.Mode, v => v.rdoOnly.IsChecked, mode => (bool?)(mode == EAppRuleMode.OnlySelected)).DisposeWith(disposables);
            this.Bind(ViewModel, vm => vm.NewName, v => v.txtName.Text).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.AddNameCmd, v => v.btnAddName).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.SaveCmd, v => v.btnSave).DisposeWith(disposables);
        });
        WindowsUtils.SetDarkBorder(this, AppManager.Instance.Config.UiItem.CurrentTheme);

        Loaded += async (_, _) =>
        {
            if (ViewModel != null)
            {
                await ViewModel.LoadServersAsync();
            }
            var names = await Task.Run(() => InstalledAppsScanner.ScanRunning()
                .Concat(InstalledAppsScanner.Scan())
                .Where(a => !a.IsFolder)
                .Select(a => Path.GetFileName(TunDirectProcessUtils.GetDiskSpelling(a.Path)))
                .ToList());
            ViewModel?.SetKnownNames(names);
        };
    }

    private void SetMode(EAppRuleMode mode)
    {
        if (ViewModel != null)
        {
            ViewModel.Mode = mode;
        }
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
            Filter = "*.exe|*.exe|*.*|*.*",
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

    private void TxtName_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        // Enter adds the name, it must not press the default button of the window
        if (e.Key == Key.Enter && txtName.Text.Trim().Length > 0 && ViewModel != null)
        {
            e.Handled = true;
            ViewModel.NewName = txtName.Text;
            ViewModel.AddNameCmd.Execute().Subscribe();
        }
    }

    private void BtnRoute_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: AppRuleItem item } button || ViewModel is not { } vm)
        {
            return;
        }
        // On one of several selected apps it changes all of them
        var entries = lstApps.SelectedItems.Contains(item)
            ? lstApps.SelectedItems.Cast<AppRuleItem>().Select(t => t.Entry).ToList()
            : [item.Entry];

        var menu = new ContextMenu
        {
            Style = (Style)FindResource("DefContextMenu"),
            PlacementTarget = button,
            Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom,
        };
        if (vm.Mode == EAppRuleMode.Bypass)
        {
            Add(ServiceLib.Resx.ResUI.AppRouteDirect, PackIconKind.Ethernet, () => vm.SetRoute(entries, null));
        }
        Add(ServiceLib.Resx.ResUI.AppRouteMain, PackIconKind.ShieldCheckOutline,
            () => vm.SetRoute(entries, vm.Mode == EAppRuleMode.Bypass ? new AppRouteItem() : null));
        menu.Items.Add(new Separator());
        foreach (var (route, name) in vm.GetUsedServers())
        {
            Add(name, PackIconKind.Earth, () => vm.SetRoute(entries, route));
        }
        Add(ServiceLib.Resx.ResUI.AppRouteChoose, PackIconKind.Magnify, async () => await vm.ChooseServerAsync(entries));
        menu.IsOpen = true;

        void Add(string text, PackIconKind icon, Action action)
        {
            var menuItem = new MenuItem
            {
                // Not the text itself: an underscore in the name of a server would become a shortcut key
                Header = new TextBlock { Text = text, MaxWidth = 340, TextTrimming = TextTrimming.CharacterEllipsis },
                Icon = new PackIcon { Kind = icon },
                Height = (double)FindResource("MenuItemHeight"),
            };
            System.Windows.Automation.AutomationProperties.SetName(menuItem, text);
            menuItem.Click += (_, _) => action();
            menu.Items.Add(menuItem);
        }
    }

    private void BtnRemove_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is AppRuleItem item)
        {
            ViewModel?.RemoveEntries([item.Entry]);
        }
    }

    private void LstApps_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Delete)
        {
            e.Handled = true;
            ViewModel?.RemoveEntries(lstApps.SelectedItems.Cast<AppRuleItem>().Select(t => t.Entry).ToList());
        }
    }
}
