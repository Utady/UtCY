using MaterialDesignColors;
using v2rayN.Common;
using MaterialDesignThemes.Wpf;
using Microsoft.Win32;

namespace v2rayN.ViewModels;

public partial class ThemeSettingViewModel : MyReactiveObject
{
    private readonly PaletteHelper _paletteHelper = new();

    public BulkObservableCollection<Swatch> Swatches { get; } = [];

    public List<ThemeOption> Themes { get; } =
    [
        new(nameof(ETheme.NavyOrange), ResUI.ThemeNavyOrange),
        new(nameof(ETheme.Dark), ResUI.ThemeDark),
        new(nameof(ETheme.Light), ResUI.ThemeLight),
        new(nameof(ETheme.Violet), ResUI.ThemeViolet),
        new(nameof(ETheme.Emerald), ResUI.ThemeEmerald),
        new(nameof(ETheme.Sky), ResUI.ThemeSky),
        new(nameof(ETheme.Ruby), ResUI.ThemeRuby),
        new(nameof(ETheme.Sand), ResUI.ThemeSand),
        new(nameof(ETheme.FollowSystem), ResUI.ThemeFollowSystem),
    ];

    /// <summary>
    /// A colour of the user's own in place of the accent of the theme
    /// </summary>
    [Reactive]
    public partial Swatch? SelectedSwatch { get; set; }

    [Reactive] public partial string CurrentTheme { get; set; }

    [Reactive] public partial int CurrentFontSize { get; set; }

    [Reactive] public partial string CurrentLanguage { get; set; }

    public ThemeSettingViewModel()
    {
        _config = AppManager.Instance.Config;

        RegisterSystemColorSet(_config, ModifyTheme);

        BindingUI();
        RestoreUI();
    }

    private void RestoreUI()
    {
        ModifyTheme();
        ModifyFontSize();
    }

    private void BindingUI()
    {
        Swatches.AddRange(new SwatchesProvider().Swatches);
        if (!_config.UiItem.ColorPrimaryName.IsNullOrEmpty())
        {
            SelectedSwatch = Swatches.FirstOrDefault(t => t.Name == _config.UiItem.ColorPrimaryName);
        }
        CurrentTheme = _config.UiItem.CurrentTheme;
        CurrentFontSize = _config.UiItem.CurrentFontSize;
        CurrentLanguage = _config.UiItem.CurrentLanguage;

        this.WhenAnyValue(x => x.CurrentTheme)
            .Where(y => y != null && !y.IsNullOrEmpty())
            .SubscribeAsync(async _ =>
             {
                 if (_config.UiItem.CurrentTheme != CurrentTheme)
                 {
                     _config.UiItem.CurrentTheme = CurrentTheme;
                     // Each theme brings its own accent
                     _config.UiItem.ColorPrimaryName = null;
                     SelectedSwatch = null;
                     ModifyTheme();
                     await ConfigHandler.SaveConfig(_config);
                 }
             });

        this.WhenAnyValue(x => x.SelectedSwatch)
             .SubscribeAsync(async _ =>
             {
                 if (_config.UiItem.ColorPrimaryName.NullIfEmpty() != SelectedSwatch?.Name)
                 {
                     _config.UiItem.ColorPrimaryName = SelectedSwatch?.Name;
                     ModifyTheme();
                     await ConfigHandler.SaveConfig(_config);
                 }
             });

        this.WhenAnyValue(x => x.CurrentFontSize)
              .Where(y => y > 0)
              .SubscribeAsync(async _ =>
              {
                  if (_config.UiItem.CurrentFontSize != CurrentFontSize)
                  {
                      _config.UiItem.CurrentFontSize = CurrentFontSize;
                      ModifyFontSize();
                      await ConfigHandler.SaveConfig(_config);
                  }
              });

        this.WhenAnyValue(x => x.CurrentLanguage)
            .Where(y => y != null && !y.IsNullOrEmpty())
            .SubscribeAsync(async _ =>
            {
                if (CurrentLanguage.IsNotEmpty() && _config.UiItem.CurrentLanguage != CurrentLanguage)
                {
                    _config.UiItem.CurrentLanguage = CurrentLanguage;
                    Thread.CurrentThread.CurrentUICulture = new(CurrentLanguage);
                    await ConfigHandler.SaveConfig(_config);
                    NoticeManager.Instance.Enqueue(ResUI.NeedRebootTips);
                }
            });
    }

    public void ModifyTheme()
    {
        var theme = _paletteHelper.GetTheme();
        UtPalette.Apply(theme, CurrentTheme, CustomAccent());
        _paletteHelper.SetTheme(theme);
        UtPalette.ApplyControlBrushes();

        WindowsUtils.SetDarkBorder(Application.Current.MainWindow, CurrentTheme);
    }

    private void ModifyFontSize()
    {
        double size = CurrentFontSize;
        if (size < Global.MinFontSize)
        {
            return;
        }

        Application.Current.Resources["StdFontSize"] = size;
        Application.Current.Resources["StdFontSize1"] = size + 1;
        Application.Current.Resources["StdFontSize-1"] = size - 1;
        Application.Current.Resources["Ut.TitleSize"] = size + 4;
    }

    private System.Windows.Media.Color? CustomAccent()
    {
        return _config.UiItem.ColorPrimaryName.IsNullOrEmpty()
            ? null
            : Swatches.FirstOrDefault(t => t.Name == _config.UiItem.ColorPrimaryName)?.ExemplarHue?.Color;
    }

    public static void RegisterSystemColorSet(Config config, Action updateFunc)
    {
        SystemEvents.UserPreferenceChanged += (s, e) =>
        {
            if ((e.Category == UserPreferenceCategory.Color || e.Category == UserPreferenceCategory.General)
                && config.UiItem.CurrentTheme == nameof(ETheme.FollowSystem))
            {
                updateFunc?.Invoke();
            }
        };
    }
}
