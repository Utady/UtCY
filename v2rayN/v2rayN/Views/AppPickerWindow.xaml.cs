using System.Windows.Controls;

namespace v2rayN.Views;

/// <summary>
/// Searchable list of apps. Click an app to select it, a selection survives a new search.
/// </summary>
public partial class AppPickerWindow
{
    private readonly HashSet<string> _selected = new(StringComparer.OrdinalIgnoreCase);
    private List<InstalledAppsScanner.InstalledApp> _apps = [];
    private bool _refreshing;

    public List<string> SelectedPaths { get; } = [];

    internal AppPickerWindow(string title, Func<List<InstalledAppsScanner.InstalledApp>> scan)
    {
        InitializeComponent();
        Title = title;
        WindowsUtils.SetDarkBorder(this, AppManager.Instance.Config.UiItem.CurrentTheme);

        txtSearch.TextChanged += (_, _) => Refresh();
        lstApps.SelectionChanged += LstApps_SelectionChanged;
        btnAdd.Click += (_, _) =>
        {
            SelectedPaths.AddRange(_apps.Select(a => a.Path).Where(_selected.Contains));
            DialogResult = true;
        };
        Loaded += async (_, _) =>
        {
            txtStatus.Text = ServiceLib.Resx.ResUI.AppPickerLoading;
            txtSearch.Focus();
            _apps = await Task.Run(scan);
            Refresh();
        };
    }

    private void LstApps_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_refreshing)
        {
            return;
        }
        foreach (InstalledAppsScanner.InstalledApp app in e.AddedItems)
        {
            _selected.Add(app.Path);
        }
        foreach (InstalledAppsScanner.InstalledApp app in e.RemovedItems)
        {
            _selected.Remove(app.Path);
        }
        UpdateStatus();
    }

    private void Refresh()
    {
        var filter = txtSearch.Text.Trim();
        var shown = _apps.Where(a => filter.Length == 0
                || a.Name.Contains(filter, StringComparison.CurrentCultureIgnoreCase)
                || a.Path.Contains(filter, StringComparison.OrdinalIgnoreCase))
            .ToList();
        _refreshing = true;
        lstApps.ItemsSource = shown;
        foreach (var app in shown.Where(a => _selected.Contains(a.Path)))
        {
            lstApps.SelectedItems.Add(app);
        }
        _refreshing = false;
        UpdateStatus();
    }

    private void UpdateStatus()
    {
        txtStatus.Text = string.Format(ServiceLib.Resx.ResUI.AppPickerStatus, lstApps.Items.Count, _apps.Count, _selected.Count);
    }
}
