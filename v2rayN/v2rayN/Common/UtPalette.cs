using System.Windows.Media;
using MaterialDesignColors;
using MaterialDesignColors.ColorManipulation;
using MaterialDesignThemes.Wpf;

namespace v2rayN.Common;

/// <summary>
/// UtCY colours, one set for each theme. The same values feed the Ut.* brushes used by our own
/// styles and the MaterialDesign theme used by the stock controls. The accent is also the colour of
/// everything that is selected or switched on, so it has to stand out from the card in every set.
/// </summary>
internal static class UtPalette
{
    internal sealed record Shades(
        bool IsDark, string Window, string Sidebar, string Card, string Border, string Hover,
        string Text, string TextMuted, string Accent, string AccentText,
        string FieldBorder, string Scroll, string Good, string Slow, string Failed);

    private static readonly Shades _dark = new(
        true, "#0F1518", "#0B1012", "#161E22", "#26323A", "#1E292E",
        "#E6EDF0", "#93A5AE", "#2BB9D1", "#03222A",
        "#5E717B", "#3A4A53", "#4CC38A", "#E2A03F", "#F0716B");

    private static readonly Shades _light = new(
        false, "#F3F6F7", "#E8EEF0", "#FFFFFF", "#D8E1E4", "#DFE8EB",
        "#14232A", "#566973", "#0A768C", "#FFFFFF",
        "#7F9199", "#B7C4CA", "#177A4C", "#9A5F0B", "#C23B37");

    private static readonly Dictionary<string, Shades> _themes = new()
    {
        [nameof(ETheme.Dark)] = _dark,
        [nameof(ETheme.Light)] = _light,
        // "Slow" is yellow here, to be told apart from the orange
        [nameof(ETheme.NavyOrange)] = new(
            true, "#0B1733", "#081127", "#11214A", "#263B70", "#1C3063",
            "#EDF2FC", "#A3B4D6", "#FF8C1A", "#0B1733",
            "#6479A8", "#3A5189", "#4ADE9B", "#FFD54A", "#FF7B86"),
        [nameof(ETheme.Violet)] = new(
            true, "#15111F", "#100C19", "#1D172B", "#352B4C", "#2A2140",
            "#EFEAF8", "#AFA3C6", "#B18CFF", "#1A0B33",
            "#70628F", "#4A3E66", "#4CC38A", "#E9B04A", "#F77C82"),
        [nameof(ETheme.Emerald)] = new(
            true, "#0D1612", "#09100D", "#14201A", "#263A30", "#1D2E25",
            "#E7F1EB", "#98AEA2", "#34D399", "#04251A",
            "#54705F", "#375045", "#7BD88F", "#E7B04B", "#F47C74"),
        [nameof(ETheme.Ruby)] = new(
            true, "#180F13", "#120A0D", "#22161B", "#40282F", "#332027",
            "#F7EAED", "#C2A2AA", "#FF5C7A", "#2B0410",
            "#8A6272", "#5A3D46", "#5CCB8F", "#EDC24E", "#FF9A6B"),
        [nameof(ETheme.Sky)] = new(
            false, "#F2F6FC", "#E4ECF8", "#FFFFFF", "#D3DEEE", "#E3ECF9",
            "#14223A", "#54657F", "#1F62D6", "#FFFFFF",
            "#7C8EAB", "#B4C2D8", "#177A4C", "#9A5F0B", "#C23B37"),
        [nameof(ETheme.Sand)] = new(
            false, "#FBF6EE", "#F3EADB", "#FFFDF9", "#E6DAC6", "#F3E8D6",
            "#2B2115", "#6E5F4B", "#B8500A", "#FFFFFF",
            "#968468", "#CDBDA4", "#1F7848", "#8A6100", "#BC3344"),
    };

    /// <summary>
    /// The bar at the top while TUN is on, the same dark green in every theme. The accent is only used
    /// when the one of the theme cannot be told apart from the green.
    /// </summary>
    private static readonly Shades _tun = new(
        true, "#0A2E21", "#0A2E21", "#0F3F2D", "#23704F", "#165640",
        "#EDF8F2", "#A9D3C0", "#4ADE9B", "#04251A",
        "#58A584", "#23704F", "#4ADE9B", "#FFD54A", "#FF9A92");

    private static Shades _current = _light;

    /// <summary>
    /// Raised after the colours of the app have changed
    /// </summary>
    public static event Action? Applied;

    /// <summary>
    /// The colours of a theme. Follow system, and a name from another version, use the choice made in Windows.
    /// </summary>
    public static Shades Get(string? theme)
    {
        return theme != null && _themes.TryGetValue(theme, out var shades) ? shades
            : WindowsUtils.IsWindowsDark() ? _dark : _light;
    }

    /// <param name="customAccent">Colour picked by the user, or null for the accent of the theme.</param>
    public static void Apply(Theme theme, string? name, Color? customAccent)
    {
        var shades = Get(name);
        _current = shades;
        theme.SetBaseTheme(shades.IsDark ? BaseTheme.Dark : BaseTheme.Light);
        var accent = customAccent ?? Parse(shades.Accent);
        var accentText = customAccent is null ? Parse(shades.AccentText) : accent.ContrastingForegroundColor();

        theme.PrimaryLight = new ColorPair(accent.Lighten(), accentText);
        theme.PrimaryMid = new ColorPair(accent, accentText);
        theme.PrimaryDark = new ColorPair(accent.Darken(), accentText);
        theme.SecondaryLight = theme.PrimaryLight;
        theme.SecondaryMid = theme.PrimaryMid;
        theme.SecondaryDark = theme.PrimaryDark;

        theme.Background = Parse(shades.Window);
        theme.Foreground = Parse(shades.Text);
        theme.Cards.Background = Parse(shades.Card);

        Set("Ut.Window", Parse(shades.Window));
        Set("Ut.Sidebar", Parse(shades.Sidebar));
        Set("Ut.Card", Parse(shades.Card));
        Set("Ut.Border", Parse(shades.Border));
        Set("Ut.Hover", Parse(shades.Hover));
        Set("Ut.Text", Parse(shades.Text));
        Set("Ut.TextMuted", Parse(shades.TextMuted));
        Set("Ut.Scroll", Parse(shades.Scroll));
        Set("Ut.SwitchOff", Parse(shades.FieldBorder));
        Set("Ut.Good", Parse(shades.Good));
        Set("Ut.Slow", Parse(shades.Slow));
        Set("Ut.Failed", Parse(shades.Failed));
        Set("Ut.Accent", accent);
        Set("Ut.AccentText", accentText);
        Set("Ut.AccentSoft", Color.FromArgb(shades.IsDark ? (byte)0x26 : (byte)0x1F, accent.R, accent.G, accent.B));
    }

    /// <summary>
    /// Stock control brushes that the MaterialDesign theme object does not cover well. Runs after the
    /// theme is applied, because applying it rewrites the same keys.
    /// </summary>
    public static void ApplyControlBrushes()
    {
        var shades = _current;
        var field = Parse(shades.FieldBorder);
        foreach (var control in new[] { "TextBox", "ComboBox", "PasswordBox" })
        {
            Set($"MaterialDesign.Brush.{control}.OutlineBorder", field);
            Set($"MaterialDesign.Brush.{control}.OutlineInactiveBorder", field);
            Set($"MaterialDesign.Brush.{control}.HoverBorder", Parse(shades.TextMuted));
        }
        Set("MaterialDesign.Brush.ScrollBar.Foreground", Parse(shades.Scroll));
        Set("MaterialDesign.Brush.ScrollBar.ActiveBackground", Parse(shades.TextMuted));
        Set("MaterialDesign.Brush.DataGrid.Border", Parse(shades.Border));
        Set("MaterialDesign.Brush.Separator.Background", Parse(shades.Border));
        Set("MaterialDesign.Brush.ToolBar.Background", Parse(shades.Window));
        Applied?.Invoke();
    }

    /// <summary>
    /// Brushes that take the place of the ones of the theme inside the bar at the top while TUN is on
    /// </summary>
    public static ResourceDictionary GetTunBrushes()
    {
        var accent = ((SolidColorBrush)Application.Current.Resources["Ut.Accent"]).Color;
        var accentText = ((SolidColorBrush)Application.Current.Resources["Ut.AccentText"]).Color;
        if (accent.ContrastRatio(Parse(_tun.Card)) < 3)
        {
            accent = Parse(_tun.Accent);
            accentText = Parse(_tun.AccentText);
        }

        var field = Parse(_tun.FieldBorder);
        var text = Parse(_tun.Text);
        return new()
        {
            ["Ut.Card"] = Create(Parse(_tun.Card)),
            ["Ut.Border"] = Create(Parse(_tun.Border)),
            ["Ut.Hover"] = Create(Parse(_tun.Hover)),
            ["Ut.Text"] = Create(text),
            ["Ut.TextMuted"] = Create(Parse(_tun.TextMuted)),
            ["Ut.SwitchOff"] = Create(field),
            ["Ut.Good"] = Create(Parse(_tun.Good)),
            ["Ut.Slow"] = Create(Parse(_tun.Slow)),
            ["Ut.Failed"] = Create(Parse(_tun.Failed)),
            ["Ut.Accent"] = Create(accent),
            ["Ut.AccentText"] = Create(accentText),
            ["Ut.AccentSoft"] = Create(Color.FromArgb(0x33, accent.R, accent.G, accent.B)),
            // The drop-downs and their lists
            ["MaterialDesign.Brush.Background"] = Create(Parse(_tun.Window)),
            ["MaterialDesign.Brush.Foreground"] = Create(text),
            ["MaterialDesign.Brush.Primary"] = Create(accent),
            ["MaterialDesign.Brush.ComboBox.OutlineBorder"] = Create(field),
            ["MaterialDesign.Brush.ComboBox.OutlineInactiveBorder"] = Create(field),
            ["MaterialDesign.Brush.ComboBox.HoverBorder"] = Create(Parse(_tun.TextMuted)),
        };
    }

    private static void Set(string key, Color color)
    {
        Application.Current.Resources[key] = Create(color);
    }

    private static SolidColorBrush Create(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    public static Color Parse(string value)
    {
        return (Color)ColorConverter.ConvertFromString(value);
    }
}
