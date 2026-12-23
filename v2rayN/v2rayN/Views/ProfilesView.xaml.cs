using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using MaterialDesignThemes.Wpf;
using v2rayN.Base;
using Point = System.Windows.Point;

namespace v2rayN.Views;

public partial class ProfilesView
{
    private static Config _config;
    private static readonly string _tag = "ProfilesView";

    public ProfilesView()
    {
        InitializeComponent();
        lstGroup.MaxHeight = Math.Floor(SystemParameters.WorkArea.Height * 0.20 / 40) * 40;

        _config = AppManager.Instance.Config;

        btnAutofitColumnWidth.Click += BtnAutofitColumnWidth_Click;
        txtServerFilter.PreviewKeyDown += TxtServerFilter_PreviewKeyDown;
        lstProfiles.PreviewKeyDown += LstProfiles_PreviewKeyDown;
        lstProfiles.SelectionChanged += LstProfiles_SelectionChanged;
        lstProfiles.LoadingRow += LstProfiles_LoadingRow;
        menuSelectAll.Click += menuSelectAll_Click;
        lstProfiles.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(LstProfiles_ScrollChanged));
        lstProfiles.AddHandler(Thumb.DragCompletedEvent, new DragCompletedEventHandler(LstProfiles_ColumnResized), true);
        DependencyPropertyDescriptor.FromProperty(FontSizeProperty, typeof(DataGrid))
            .AddValueChanged(lstProfiles, (_, _) => Dispatcher.BeginInvoke(MeasureColumns, DispatcherPriority.Loaded));

        if (_config.UiItem.EnableDragDropSort)
        {
            lstProfiles.AllowDrop = true;
            lstProfiles.PreviewMouseLeftButtonDown += LstProfiles_PreviewMouseLeftButtonDown;
            lstProfiles.MouseMove += LstProfiles_MouseMove;
            lstProfiles.DragEnter += LstProfiles_DragEnter;
            lstProfiles.Drop += LstProfiles_Drop;
        }

        this.WhenActivated(disposables =>
        {
            this.OneWayBind(ViewModel, vm => vm.ProfileItems, v => v.lstProfiles.ItemsSource).DisposeWith(disposables);
            this.WhenAnyValue(v => v.ViewModel.IsGrouped).Subscribe(SetGrouped).DisposeWith(disposables);
            this.Bind(ViewModel, vm => vm.SelectedProfile, v => v.lstProfiles.SelectedItem).DisposeWith(disposables);

            this.OneWayBind(ViewModel, vm => vm.SubItems, v => v.lstGroup.ItemsSource).DisposeWith(disposables);
            this.Bind(ViewModel, vm => vm.SelectedSub, v => v.lstGroup.SelectedItem).DisposeWith(disposables);
            this.Bind(ViewModel, vm => vm.ServerFilter, v => v.txtServerFilter.Text).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.AddSubCmd, v => v.btnAddSub).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.EditSubCmd, v => v.btnEditSub).DisposeWith(disposables);

            //servers delete
            this.BindCommand(ViewModel, vm => vm.EditServerCmd, v => v.menuEditServer).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.RemoveServerCmd, v => v.menuRemoveServer).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.RemoveDuplicateServerCmd, v => v.menuRemoveDuplicateServer).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.CopyServerCmd, v => v.menuCopyServer).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.SetDefaultServerCmd, v => v.menuSetDefaultServer).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.ShareServerCmd, v => v.menuShareServer).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.GenGroupAllServerCmd, v => v.menuGenGroupAllServer).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.GenGroupRegionServerCmd, v => v.menuGenGroupRegionServer).DisposeWith(disposables);

            //servers move
            this.OneWayBind(ViewModel, vm => vm.SubItems, v => v.cmbMoveToGroup.ItemsSource).DisposeWith(disposables);
            this.Bind(ViewModel, vm => vm.SelectedMoveToGroup, v => v.cmbMoveToGroup.SelectedItem).DisposeWith(disposables);

            this.BindCommand(ViewModel, vm => vm.MoveTopCmd, v => v.menuMoveTop).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.MoveUpCmd, v => v.menuMoveUp).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.MoveDownCmd, v => v.menuMoveDown).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.MoveBottomCmd, v => v.menuMoveBottom).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.MoveGroupUpCmd, v => v.menuMoveGroupUp).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.MoveGroupDownCmd, v => v.menuMoveGroupDown).DisposeWith(disposables);
            this.OneWayBind(ViewModel, vm => vm.HasSeveralGroups, v => v.menuMoveGroupUp.Visibility).DisposeWith(disposables);
            this.OneWayBind(ViewModel, vm => vm.HasSeveralGroups, v => v.menuMoveGroupDown.Visibility).DisposeWith(disposables);

            //servers ping
            this.BindCommand(ViewModel, vm => vm.MixedTestServerCmd, v => v.menuMixedTestServer).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.TcpingServerCmd, v => v.menuTcpingServer).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.RealPingServerCmd, v => v.menuRealPingServer).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.UdpTestServerCmd, v => v.menuUdpTestServer).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.SpeedServerCmd, v => v.menuSpeedServer).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.SortServerResultCmd, v => v.menuSortServerResult).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.RemoveInvalidServerResultCmd, v => v.menuRemoveInvalidServerResult).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.FastRealPingCmd, v => v.btnFastRealPing).DisposeWith(disposables);

            //servers export
            this.BindCommand(ViewModel, vm => vm.Export2ClientConfigCmd, v => v.menuExport2ClientConfig).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.Export2ClientConfigClipboardCmd, v => v.menuExport2ClientConfigClipboard).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.Export2ShareUrlCmd, v => v.menuExport2ShareUrl).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.Export2ShareUrlBase64Cmd, v => v.menuExport2ShareUrlBase64).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.Export2InnerUriCmd, v => v.menuExport2InnerUri).DisposeWith(disposables);

            ViewModel.ShowYesNoInteraction.RegisterHandler(interaction =>
            {
                var message = interaction.Input;
                var result = UI.ShowYesNo(message) != MessageBoxResult.No;
                interaction.SetOutput(result);
            }).DisposeWith(disposables);

            ViewModel.SaveFileDialogInteraction.RegisterHandler(async interaction =>
            {
                var viewModel = ViewModel;
                if (viewModel is null)
                {
                    interaction.SetOutput(false);
                    return;
                }
                var profileItem = interaction.Input;
                if (UI.SaveFileDialog(out var fileName, "Config|*.json") != true)
                {
                    interaction.SetOutput(false);
                    return;
                }
                await viewModel.Export2ClientConfigResult(fileName, profileItem);
                interaction.SetOutput(true);
            }).DisposeWith(disposables);

            ViewModel.SetClipboardDataInteraction.RegisterHandler(interaction =>
            {
                var strData = interaction.Input;
                WindowsUtils.SetClipboardData(strData);
                interaction.SetOutput(RxVoid.Default);
            }).DisposeWith(disposables);

            ViewModel.ProfilesFocusInteraction.RegisterHandler(interaction =>
            {
                lstProfiles.Focus();
                interaction.SetOutput(RxVoid.Default);
            }).DisposeWith(disposables);

            ViewModel.ShareServerInteraction.RegisterHandler(async interaction =>
            {
                var url = interaction.Input;
                if (url.IsNullOrEmpty())
                {
                    interaction.SetOutput(RxVoid.Default);
                    return;
                }
                await ShareServer(url);
                interaction.SetOutput(RxVoid.Default);
            }).DisposeWith(disposables);

            ViewModel.DispatcherRefreshServersBizInteraction.RegisterHandler(interaction =>
            {
                Application.Current?.Dispatcher.Invoke(RefreshServersBiz, DispatcherPriority.Normal);
                interaction.SetOutput(RxVoid.Default);
            }).DisposeWith(disposables);

            ViewModel.AdjustMainLvColWidthInteraction.RegisterHandler(interaction =>
            {
                // Comes from the update of the subscriptions, which runs in the background
                Dispatcher.Invoke(AutofitColumnWidth);
                interaction.SetOutput(RxVoid.Default);
            }).DisposeWith(disposables);

            AppEvents.AppExitRequested
              .AsObservable()
              .ObserveOn(RxSchedulers.MainThreadScheduler)
              .Subscribe(_ => StorageUI())
              .DisposeWith(disposables);
        });

        RestoreUI();
    }

    #region Event

    public async Task ShareServer(string url)
    {
        var img = QRCodeWindowsUtils.GetQRCode(url);
        var dialog = new QrcodeView()
        {
            imgQrcode = { Source = img },
            txtContent = { Text = url },
        };

        await DialogHost.Show(dialog, "RootDialog");
    }

    public void RefreshServersBiz()
    {
        MeasureColumns();
        if (lstProfiles.SelectedIndex > 0)
        {
            lstProfiles.ScrollIntoView(lstProfiles.SelectedItem, null);
        }
    }

    private void LstProfiles_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (ViewModel != null)
        {
            ViewModel.SelectedProfiles = lstProfiles.SelectedItems.Cast<ProfileItemModel>().ToList();
        }
    }

    private void SetGrouped(bool grouped)
    {
        var descriptions = lstProfiles.Items.GroupDescriptions;
        if (grouped == descriptions.Count > 0)
        {
            return;
        }
        descriptions.Clear();
        if (grouped)
        {
            descriptions.Add(new PropertyGroupDescription(nameof(ProfileItemModel.Group)));
        }
    }

    private void GroupMoveUp_Click(object sender, RoutedEventArgs e)
    {
        MoveGroup(sender, true);
    }

    private void GroupMoveDown_Click(object sender, RoutedEventArgs e)
    {
        MoveGroup(sender, false);
    }

    private void MoveGroup(object sender, bool up)
    {
        if ((sender as FrameworkElement)?.Tag is ServerGroupModel group)
        {
            ViewModel?.MoveGroup(group, up);
        }
    }

    /// <summary>
    /// The tab stays as it is, the menu is about the one that was clicked
    /// </summary>
    private void Chip_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
    }

    private void SubMenu_Opening(object sender, ContextMenuEventArgs e)
    {
        var (id, canUpdate) = (sender as FrameworkElement)?.DataContext switch
        {
            SubItem item => (item.Id ?? "", item.Id.IsNullOrEmpty() ? lstGroup.Items.Count > 1 : item.Url.IsNotEmpty()),
            CollectionViewGroup { Name: ServerGroupModel group } => (group.Id, group.CanUpdate),
            _ => ("", false),
        };
        // Not for "All" and "No Sub"
        var canEdit = id.Length > 0;
        // The menu of the servers would open instead
        e.Handled = !canUpdate && !canEdit;
        if (sender is not FrameworkElement { ContextMenu: { } menu } || e.Handled)
        {
            return;
        }
        menu.Tag = id;
        bool[] visible = [canUpdate, canUpdate, canUpdate && canEdit, canEdit];
        for (var i = 0; i < visible.Length; i++)
        {
            ((UIElement)menu.Items[i]).Visibility = visible[i] ? Visibility.Visible : Visibility.Collapsed;
        }
        ((MenuItem)menu.Items[0]).Header = id.Length > 0 ? ResUI.menuSubGroupUpdateViaProxy : ResUI.menuSubUpdateViaProxy;
        ((MenuItem)menu.Items[1]).Header = id.Length > 0 ? ResUI.menuSubGroupUpdate : ResUI.menuSubUpdate;
    }

    private void SubUpdateViaProxy_Click(object sender, RoutedEventArgs e) => UpdateSubscription(sender, true);

    private void SubUpdate_Click(object sender, RoutedEventArgs e) => UpdateSubscription(sender, false);

    private void UpdateSubscription(object sender, bool viaProxy)
    {
        if ((sender as MenuItem)?.Parent is ContextMenu { Tag: string id })
        {
            ViewModel?.UpdateSubscription(id, viaProxy);
        }
    }

    private void SubEdit_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as MenuItem)?.Parent is ContextMenu { Tag: string id })
        {
            ViewModel?.EditSubAsync(id).ContinueWith(_ => { });
        }
    }

    private void LstProfiles_LoadingRow(object? sender, DataGridRowEventArgs e)
    {
        e.Row.Header = $" {(e.Row.Item as ProfileItemModel)?.RowNumber}";
    }

    private void LstProfiles_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_config.UiItem.DoubleClick2Activate)
        {
            ViewModel?.SetDefaultServer();
        }
        else
        {
            ViewModel?.EditServerAsync();
        }
    }

    private void LstProfiles_ColumnHeader_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not DataGridColumnHeader colHeader || colHeader.TabIndex < 0 || colHeader.Column == null)
        {
            return;
        }

        var colName = ((MyDGTextColumn)colHeader.Column).ExName;
        ViewModel?.SortServer(colName);
    }

    private void menuSelectAll_Click(object sender, RoutedEventArgs e)
    {
        lstProfiles.SelectAll();
    }

    private void LstProfiles_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.IsKeyDown(Key.LeftCtrl) || Keyboard.IsKeyDown(Key.RightCtrl))
        {
            switch (e.Key)
            {
                case Key.A:
                    menuSelectAll_Click(null, null);
                    break;

                case Key.C:
                    ViewModel?.Export2ShareUrlAsync(false);
                    break;

                case Key.D:
                    ViewModel?.EditServerAsync();
                    break;

                case Key.F:
                    ViewModel?.ShareServerAsync();
                    break;

                case Key.O:
                    ViewModel?.ServerSpeedtest(ESpeedActionType.Tcping);
                    break;

                case Key.R:
                    ViewModel?.ServerSpeedtest(ESpeedActionType.Realping);
                    break;

                case Key.T:
                    ViewModel?.ServerSpeedtest(ESpeedActionType.Speedtest);
                    break;

                case Key.E:
                    ViewModel?.ServerSpeedtest(ESpeedActionType.Mixedtest);
                    break;
            }
        }
        else
        {
            switch (e.Key)
            {
                case Key.Enter:
                    //case Key.Return:
                    ViewModel?.SetDefaultServer();
                    break;

                case Key.Delete:
                case Key.Back:
                    ViewModel?.RemoveServerAsync();
                    break;

                case Key.T:
                    ViewModel?.MoveServer(EMove.Top);
                    break;

                case Key.U:
                    ViewModel?.MoveServer(EMove.Up);
                    break;

                case Key.D:
                    ViewModel?.MoveServer(EMove.Down);
                    break;

                case Key.B:
                    ViewModel?.MoveServer(EMove.Bottom);
                    break;

                case Key.Escape:
                    ViewModel?.ServerSpeedtestStop();
                    break;
            }
        }
    }

    private void BtnAutofitColumnWidth_Click(object sender, RoutedEventArgs e)
    {
        AutofitColumnWidth();
    }

    private void TxtServerFilter_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Return)
        {
            ViewModel?.RefreshServers();
        }
    }

    #endregion Event

    #region UI

    private const double CellPadding = 22;
    private const double ScrollBarWidth = 10;

    // Widths the user has chosen. They are kept as they are while the window gets smaller or wider.
    private readonly Dictionary<string, double> _wanted = [];

    private readonly Dictionary<string, double> _min = [];
    private readonly Dictionary<string, double> _content = [];

    // Columns that are switched off in the settings
    private readonly HashSet<string> _off = [];

    private Dictionary<string, double> _shown = [];
    private double _viewport;

    /// <summary>
    /// The first ones are always shown, the last ones step aside first when the window gets smaller
    /// </summary>
    private static readonly string[][] _order =
        [["DelayVal", "Remarks", "ConfigType"], ["SpeedVal"], ["Network"], ["StreamSecurity"], ["IpInfo"], ["TodayUp", "TodayDown"], ["TotalUp", "TotalDown"]];

    private IEnumerable<MyDGTextColumn> Columns => lstProfiles.Columns.Cast<MyDGTextColumn>();

    // The drawer of a group ends before the edge
    private double AvailableWidth => _viewport - lstProfiles.RowHeaderWidth - (ViewModel?.IsGrouped == true ? 20 : 6);

    private void RestoreUI()
    {
        try
        {
            var displayIndex = 0;
            foreach (var item in _config.UiItem.MainColumnItem.OrderBy(t => t.Index).ToList())
            {
                var column = Columns.FirstOrDefault(t => t.ExName == item.Name);
                if (column == null)
                {
                    continue;
                }
                if (item.Width < 0)
                {
                    _off.Add(item.Name);
                }
                else
                {
                    _wanted[item.Name] = item.Width;
                    column.DisplayIndex = displayIndex++;
                }
            }
            foreach (var column in Columns)
            {
                _wanted.TryAdd(column.ExName, column.Width.Value);
                if (column.ExName.StartsWith("to", StringComparison.OrdinalIgnoreCase))
                {
                    SetOff(column.ExName, !_config.GuiItem.EnableStatistics);
                }
                if (column.ExName == "IpInfo")
                {
                    SetOff(column.ExName, _config.SpeedTestItem.IPAPIUrl.IsNullOrEmpty() || _config.UiItem.HideColumnIpInfo);
                }
                column.Visibility = _off.Contains(column.ExName) ? Visibility.Collapsed : Visibility.Visible;
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
        }
    }

    private void SetOff(string name, bool off)
    {
        if (off)
        {
            _off.Add(name);
        }
        else
        {
            _off.Remove(name);
        }
    }

    private void StorageUI()
    {
        try
        {
            // A column that has no room right now is not switched off
            _config.UiItem.MainColumnItem = Columns.Select(t => new ColumnItem
            {
                Name = t.ExName,
                Width = _off.Contains(t.ExName) ? -1 : (int)_wanted[t.ExName],
                Index = t.DisplayIndex
            }).ToList();
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
        }
    }

    private void LstProfiles_ScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (e.ViewportWidthChange == 0 || e.OriginalSource is not ScrollViewer { TemplatedParent: DataGrid } view)
        {
            return;
        }
        // The columns decide how high the titles are, and with that whether there is a scroll bar. Its width is always
        // left out, or a list that just fits would switch between two layouts without end.
        var width = view.ActualWidth - ScrollBarWidth;
        if (width != _viewport)
        {
            _viewport = width;
            FitColumns();
        }
    }

    private void LstProfiles_ColumnResized(object sender, DragCompletedEventArgs e)
    {
        if (FindAncestor<DataGridColumnHeader>((DependencyObject)e.OriginalSource) != null)
        {
            Dispatcher.BeginInvoke(KeepResizedColumn, DispatcherPriority.Loaded);
        }
    }

    private void KeepResizedColumn()
    {
        var resized = Columns.FirstOrDefault(t => _shown.TryGetValue(t.ExName, out var width) && Math.Abs(t.ActualWidth - width) > 1);
        if (resized == null)
        {
            return;
        }
        var columns = _shown.Select(t => new FitColumn(t.Key, _min[t.Key], _content[t.Key], t.Value, 0));
        var widths = ColumnFitHandler.Resize(AvailableWidth, columns, resized.ExName, resized.ActualWidth);
        foreach (var (name, width) in widths)
        {
            _wanted[name] = width;
        }
        ShowColumns(widths);
    }

    /// <summary>
    /// Shares the window among the columns by what is in them
    /// </summary>
    private void AutofitColumnWidth()
    {
        MeasureColumns();
        foreach (var (name, width) in _content)
        {
            _wanted[name] = width;
        }
        FitColumns();
    }

    private void MeasureColumns()
    {
        try
        {
            var size = lstProfiles.FontSize;
            var scale = size / 13;
            foreach (var column in Columns)
            {
                var name = column.ExName;
                var content = GetTexts(name).Where(t => t.IsNotEmpty()).Distinct().OrderByDescending(t => t.Length).Take(20)
                    .Select(t => GetWidth(t, size)).DefaultIfEmpty(0).Max() + CellPadding;
                var header = GetHeaderWidth(column.Header?.ToString() ?? "", size - 1, 80 * scale) + CellPadding;

                _content[name] = Math.Max(Math.Min(content, 420 * scale), header);
                _min[name] = Math.Ceiling(Math.Max(header, Math.Min(content, name switch
                {
                    "Remarks" => 110 * scale,
                    "DelayVal" => 100 * scale,
                    _ => 130 * scale,
                })));
            }
            FitColumns();
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
        }
    }

    private IEnumerable<string?> GetTexts(string name)
    {
        var items = ViewModel?.ProfileItems ?? [];
        return name switch
        {
            // They change while the servers are tested
            "DelayVal" => ["99999", ResUI.Speedtesting, ResUI.SpeedtestingWait],
            "SpeedVal" => ["999.99"],
            "ConfigType" => items.Select(t => t.ConfigType.ToString()),
            "Remarks" => items.Select(t => t.Remarks),
            "Network" => items.Select(t => t.Network),
            "StreamSecurity" => items.Select(t => t.StreamSecurity),
            "SubRemarks" => items.Select(t => t.SubRemarks),
            "IpInfo" => items.Select(t => t.IpInfo),
            "TodayUp" => items.Select(t => t.TodayUp),
            "TodayDown" => items.Select(t => t.TodayDown),
            "TotalUp" => items.Select(t => t.TotalUp),
            "TotalDown" => items.Select(t => t.TotalDown),
            _ => [],
        };
    }

    /// <summary>
    /// A long title may take two lines
    /// </summary>
    private double GetHeaderWidth(string text, double size, double max)
    {
        var width = GetWidth(text, size);
        var words = text.Split(' ');
        return width <= max || words.Length < 2
            ? width
            : Enumerable.Range(1, words.Length - 1)
                .Min(i => Math.Max(GetWidth(string.Join(' ', words[..i]), size), GetWidth(string.Join(' ', words[i..]), size)));
    }

    /// <summary>
    /// Only for a text that is cut
    /// </summary>
    private void CellText_ToolTipOpening(object sender, ToolTipEventArgs e)
    {
        e.Handled = sender is not TextBlock text || GetWidth(text.Text, text.FontSize) <= text.ActualWidth;
    }

    private double GetWidth(string text, double size)
    {
        // The active server is semibold
        var typeface = new Typeface(lstProfiles.FontFamily, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        return new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, typeface, size, Brushes.Black, null,
            TextFormattingMode.Display, VisualTreeHelper.GetDpi(this).PixelsPerDip).WidthIncludingTrailingWhitespace;
    }

    private void FitColumns()
    {
        if (_viewport <= 0)
        {
            return;
        }
        if (_min.Count == 0)
        {
            MeasureColumns();
            return;
        }
        var columns = Columns.Where(t => !_off.Contains(t.ExName))
            .Select(t => new FitColumn(t.ExName, _min[t.ExName], _content[t.ExName], _wanted[t.ExName], GetRank(t.ExName)));
        ShowColumns(ColumnFitHandler.Fit(AvailableWidth, columns));
    }

    private int GetRank(string name)
    {
        // The name of the subscription is on the header of the group too
        return name == "SubRemarks" && ViewModel?.IsGrouped == true
            ? FitColumn.Spare
            : Array.FindIndex(_order, t => t.Contains(name)) is >= 0 and var rank ? rank : _order.Length;
    }

    private void ShowColumns(Dictionary<string, double> widths)
    {
        _shown = widths;
        foreach (var column in Columns)
        {
            if (widths.TryGetValue(column.ExName, out var width))
            {
                column.MinWidth = Math.Min(_min[column.ExName], width);
                column.Width = width;
                column.Visibility = Visibility.Visible;
            }
            else
            {
                column.Visibility = Visibility.Collapsed;
            }
        }
    }

    #endregion UI

    #region Drag and Drop

    private Point startPoint = new();
    private int startIndex = -1;
    private readonly string formatData = "ProfileItemModel";

    /// <summary>
    /// Helper to search up the VisualTree
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="current"></param>
    /// <returns></returns>
    private static T? FindAncestor<T>(DependencyObject current) where T : DependencyObject
    {
        do
        {
            if (current is T)
            {
                return (T)current;
            }
            current = VisualTreeHelper.GetParent(current);
        }
        while (current != null);
        return null;
    }

    private void LstProfiles_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        // Get current mouse position
        startPoint = e.GetPosition(null);
    }

    private void LstProfiles_MouseMove(object sender, MouseEventArgs e)
    {
        // Get the current mouse position
        var mousePos = e.GetPosition(null);
        var diff = startPoint - mousePos;

        if (e.LeftButton == MouseButtonState.Pressed &&
            (Math.Abs(diff.X) > SystemParameters.MinimumHorizontalDragDistance ||
                   Math.Abs(diff.Y) > SystemParameters.MinimumVerticalDragDistance))
        {
            // Get the dragged Item
            if (sender is not DataGrid listView)
            {
                return;
            }

            var listViewItem = FindAncestor<DataGridRow>((DependencyObject)e.OriginalSource);
            if (listViewItem == null)
            {
                return;           // Abort
            }
            // Find the data behind the ListViewItem
            var item = listViewItem.Item as ProfileItemModel;
            if (item == null)
            {
                return;                   // Abort
            }
            // Initialize the drag & drop operation
            startIndex = lstProfiles.SelectedIndex;
            DataObject dragData = new(formatData, item);
            DragDrop.DoDragDrop(listViewItem, dragData, DragDropEffects.Copy | DragDropEffects.Move);
        }
    }

    private void LstProfiles_DragEnter(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(formatData) || sender != e.Source)
        {
            e.Effects = DragDropEffects.None;
        }
    }

    private void LstProfiles_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(formatData) && sender == e.Source)
        {
            // Get the drop Item destination
            if (sender is not DataGrid listView)
            {
                return;
            }

            var listViewItem = FindAncestor<DataGridRow>((DependencyObject)e.OriginalSource);
            if (listViewItem == null)
            {
                // Abort
                e.Effects = DragDropEffects.None;
                return;
            }
            // Find the data behind the Item
            var item = listViewItem.Item as ProfileItemModel;
            if (item == null)
            {
                return;
            }
            // Move item into observable collection
            // (this will be automatically reflected to lstView.ItemsSource)
            e.Effects = DragDropEffects.Move;

            ViewModel?.MoveServerTo(startIndex, item);

            startIndex = -1;
        }
    }

    #endregion Drag and Drop
}
