using System.Windows.Controls;
using System.Windows.Media;

namespace v2rayN.Views;

/// <summary>
/// Custom: searchable list of installed apps / games for the "Direct apps (bypass TUN)" list.
/// Click items to select (multi-select), then "Add selected".
/// </summary>
internal sealed class InstalledAppsPickerWindow : Window
{
    private readonly TextBox _search = new() { Margin = new Thickness(8), MinHeight = 28 };
    private readonly ListBox _list = new() { Margin = new Thickness(8, 0, 8, 0), SelectionMode = SelectionMode.Multiple };
    private readonly TextBlock _status = new() { Margin = new Thickness(8), VerticalAlignment = VerticalAlignment.Center };
    private readonly HashSet<string> _selected = new(StringComparer.OrdinalIgnoreCase);
    private List<InstalledAppsScanner.InstalledApp> _apps = [];
    private bool _refreshing;

    public List<string> SelectedPaths { get; } = [];

    public InstalledAppsPickerWindow()
    {
        Title = "Installed apps and games";
        Width = 620;
        Height = 640;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;

        var addButton = new Button { Content = "Add selected", Margin = new Thickness(8), MinWidth = 110, IsDefault = true };
        var cancelButton = new Button { Content = "Cancel", Margin = new Thickness(8), MinWidth = 90, IsCancel = true };
        addButton.Click += (_, _) =>
        {
            SelectedPaths.AddRange(_apps.Where(a => _selected.Contains(a.Path)).Select(a => a.Path));
            DialogResult = true;
        };

        var searchLabel = new TextBlock { Text = "Search:", Margin = new Thickness(8, 8, 0, 8), VerticalAlignment = VerticalAlignment.Center };
        var top = new DockPanel();
        DockPanel.SetDock(searchLabel, Dock.Left);
        top.Children.Add(searchLabel);
        top.Children.Add(_search);

        var bottom = new DockPanel();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        buttons.Children.Add(addButton);
        buttons.Children.Add(cancelButton);
        DockPanel.SetDock(buttons, Dock.Right);
        bottom.Children.Add(buttons);
        bottom.Children.Add(_status);

        var root = new DockPanel();
        DockPanel.SetDock(top, Dock.Top);
        DockPanel.SetDock(bottom, Dock.Bottom);
        root.Children.Add(top);
        root.Children.Add(bottom);
        root.Children.Add(_list);
        Content = root;

        _search.TextChanged += (_, _) => Refresh();
        _list.SelectionChanged += (_, e) =>
        {
            if (_refreshing)
            {
                return;
            }
            foreach (ListBoxItem item in e.AddedItems)
            {
                _selected.Add((string)item.Tag);
            }
            foreach (ListBoxItem item in e.RemovedItems)
            {
                _selected.Remove((string)item.Tag);
            }
            UpdateStatus();
        };

        Loaded += async (_, _) =>
        {
            _status.Text = "Loading...";
            _search.Focus();
            _apps = await Task.Run(InstalledAppsScanner.Scan);
            Refresh();
        };
    }

    private void Refresh()
    {
        var filter = _search.Text?.Trim() ?? string.Empty;
        _refreshing = true;
        _list.Items.Clear();
        foreach (var app in _apps.Where(a => filter.Length == 0
                     || a.Name.Contains(filter, StringComparison.CurrentCultureIgnoreCase)
                     || a.Path.Contains(filter, StringComparison.OrdinalIgnoreCase)))
        {
            var panel = new StackPanel { Margin = new Thickness(2) };
            panel.Children.Add(new TextBlock
            {
                Text = app.IsFolder ? $"{app.Name}   [{app.Source} - whole folder]" : app.Name,
                FontWeight = FontWeights.SemiBold,
            });
            panel.Children.Add(new TextBlock
            {
                Text = app.Path,
                FontSize = 11,
                Foreground = Brushes.Gray,
                TextTrimming = TextTrimming.CharacterEllipsis,
            });
            var item = new ListBoxItem { Content = panel, Tag = app.Path, ToolTip = app.Path };
            _list.Items.Add(item);
            if (_selected.Contains(app.Path))
            {
                item.IsSelected = true;
            }
        }
        _refreshing = false;
        UpdateStatus();
    }

    private void UpdateStatus()
    {
        _status.Text = $"{_list.Items.Count} of {_apps.Count} shown, {_selected.Count} selected";
    }
}
