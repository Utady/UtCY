using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace v2rayN.Views;

/// <summary>
/// Custom: "Direct apps (bypass TUN)" section of the TUN tab.
/// Built from code (no XAML edits) so it survives upstream changes to OptionSettingWindow.xaml.
/// Hooked by a single InitTunDirectAppsSection() call in the constructor.
/// </summary>
public partial class OptionSettingWindow
{
    private TextBox? _txtTunDirectProcesses;
    private Button? _btnTunDirectAddRunning;

    private void InitTunDirectAppsSection()
    {
        try
        {
            var grid = FindTunTabGrid();
            if (grid == null)
            {
                Logging.SaveLog("Custom direct apps: TUN tab not found");
                return;
            }

            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var row = grid.RowDefinitions.Count - 1;

            var label = new TextBlock
            {
                Text = "Direct apps (bypass TUN)",
                VerticalAlignment = VerticalAlignment.Top,
            };
            ApplyStyle(label, "ToolbarTextBlock");
            ApplyMargin(label, "Margin8");
            Place(grid, label, row, 0);

            _txtTunDirectProcesses = new TextBox
            {
                MinWidth = 420,
                MaxWidth = 600,
                VerticalAlignment = VerticalAlignment.Stretch,
                AcceptsReturn = true,
                BorderThickness = new Thickness(1),
                MinLines = 6,
                MaxLines = 14,
                TextWrapping = TextWrapping.NoWrap,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            };
            ApplyStyle(_txtTunDirectProcesses, "DefTextBox");
            ApplyMargin(_txtTunDirectProcesses, "Margin8");
            Place(grid, _txtTunDirectProcesses, row, Math.Min(1, grid.ColumnDefinitions.Count - 1));

            var panel = new StackPanel { Orientation = Orientation.Vertical, VerticalAlignment = VerticalAlignment.Top };
            ApplyMargin(panel, "Margin4");
            panel.Children.Add(MakeButton("Add app (.exe)...", BtnTunDirectAddExe_Click));
            panel.Children.Add(MakeButton("Add game folder...", BtnTunDirectAddFolder_Click));
            panel.Children.Add(MakeButton("Add installed app...", BtnTunDirectAddInstalled_Click));
            _btnTunDirectAddRunning = MakeButton("Add running app...", BtnTunDirectAddRunning_Click);
            panel.Children.Add(_btnTunDirectAddRunning);
            var tip = new TextBlock
            {
                MaxWidth = 260,
                TextWrapping = TextWrapping.Wrap,
                Text = "One per line: exe name (game.exe), full exe path, or a folder (all apps inside it). "
                       + "These apps go out directly through your network adapter, not through the proxy. "
                       + "Restart the service after saving.",
            };
            ApplyStyle(tip, "ToolbarTextBlock");
            ApplyMargin(tip, "Margin4");
            panel.Children.Add(tip);
            Place(grid, panel, row, Math.Min(2, grid.ColumnDefinitions.Count - 1));

            // Two-way sync with the view model (assigned by the view locator after construction)
            this.WhenAnyValue(v => v.ViewModel).Subscribe(vm =>
            {
                if (vm != null && _txtTunDirectProcesses != null)
                {
                    _txtTunDirectProcesses.Text = vm.TunDirectProcesses ?? string.Empty;
                }
            });
            _txtTunDirectProcesses.TextChanged += (_, _) =>
            {
                if (ViewModel != null)
                {
                    ViewModel.TunDirectProcesses = _txtTunDirectProcesses.Text;
                }
            };
        }
        catch (Exception ex)
        {
            Logging.SaveLog("Custom direct apps", ex);
        }
    }

    private Grid? FindTunTabGrid()
    {
        var tab = FindLogical<TabItem>(this)
            .FirstOrDefault(t => Equals(t.Header, ServiceLib.Resx.ResUI.TbSettingsTunMode));
        if (tab?.Content is not DependencyObject content)
        {
            return null;
        }
        return content as Grid ?? FindLogical<Grid>(content).FirstOrDefault();
    }

    private static IEnumerable<T> FindLogical<T>(DependencyObject parent) where T : DependencyObject
    {
        foreach (var child in LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>())
        {
            if (child is T match)
            {
                yield return match;
            }
            foreach (var nested in FindLogical<T>(child))
            {
                yield return nested;
            }
        }
    }

    private static void Place(Grid grid, UIElement element, int row, int column)
    {
        Grid.SetRow(element, row);
        Grid.SetColumn(element, Math.Max(0, column));
        grid.Children.Add(element);
    }

    private void ApplyStyle(FrameworkElement element, string key)
    {
        if (TryFindResource(key) is Style style && style.TargetType.IsInstanceOfType(element))
        {
            element.Style = style;
        }
    }

    private void ApplyMargin(FrameworkElement element, string key)
    {
        element.Margin = TryFindResource(key) is Thickness t ? t : new Thickness(4);
    }

    private Button MakeButton(string text, RoutedEventHandler onClick)
    {
        var button = new Button { Content = text };
        ApplyStyle(button, "DefButton");
        ApplyMargin(button, "Margin4");
        button.Click += onClick;
        return button;
    }

    private void AddTunDirectProcesses(IEnumerable<string> items)
    {
        if (_txtTunDirectProcesses == null)
        {
            return;
        }
        var list = TunDirectProcessUtils.ParseText(_txtTunDirectProcesses.Text);
        list.AddRange(items);
        _txtTunDirectProcesses.Text = string.Join(Environment.NewLine, TunDirectProcessUtils.Normalize(list));
    }

    private void BtnTunDirectAddExe_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Multiselect = true,
            Filter = "Applications (*.exe)|*.exe|All files (*.*)|*.*",
            DereferenceLinks = true,
        };
        if (dialog.ShowDialog(this) == true)
        {
            AddTunDirectProcesses(dialog.FileNames);
        }
    }

    private void BtnTunDirectAddFolder_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog
        {
            Multiselect = true,
            Title = "Select game / app folder (every program inside it will bypass the proxy)",
        };
        if (dialog.ShowDialog(this) == true)
        {
            AddTunDirectProcesses(dialog.FolderNames.Select(f => f.TrimEnd('\\') + "\\"));
        }
    }

    private void BtnTunDirectAddInstalled_Click(object sender, RoutedEventArgs e)
    {
        var picker = new InstalledAppsPickerWindow { Owner = this };
        if (picker.ShowDialog() == true && picker.SelectedPaths.Count > 0)
        {
            AddTunDirectProcesses(picker.SelectedPaths);
        }
    }

    private void BtnTunDirectAddRunning_Click(object sender, RoutedEventArgs e)
    {
        var self = Environment.ProcessId;
        var windowsDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var entries = new List<(string Title, string Path)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var proc in Process.GetProcesses())
        {
            try
            {
                if (proc.Id == self || proc.SessionId == 0)
                {
                    continue;
                }
                string? path = null;
                try
                {
                    path = proc.MainModule?.FileName;
                }
                catch
                {
                    // access denied (elevated / protected process)
                }
                if (string.IsNullOrEmpty(path)
                    || path.StartsWith(windowsDir, StringComparison.OrdinalIgnoreCase)
                    || !seen.Add(path))
                {
                    continue;
                }
                var title = proc.MainWindowTitle;
                entries.Add((string.IsNullOrEmpty(title) ? Path.GetFileName(path) : $"{Path.GetFileName(path)}  -  {title}", path));
            }
            catch
            {
                // process exited
            }
            finally
            {
                proc.Dispose();
            }
        }

        var menu = new ContextMenu
        {
            PlacementTarget = _btnTunDirectAddRunning,
            Placement = PlacementMode.Bottom,
            MaxHeight = 500,
        };
        if (entries.Count == 0)
        {
            menu.Items.Add(new MenuItem { Header = "No running apps found", IsEnabled = false });
        }
        foreach (var (title, path) in entries.OrderBy(t => t.Title, StringComparer.OrdinalIgnoreCase))
        {
            // TextBlock header so underscores in names are not treated as access keys
            var item = new MenuItem { Header = new TextBlock { Text = title }, ToolTip = path };
            item.Click += (_, _) => AddTunDirectProcesses([path]);
            menu.Items.Add(item);
        }
        menu.IsOpen = true;
    }
}
