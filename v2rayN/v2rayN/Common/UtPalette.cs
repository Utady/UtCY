using System.Windows.Media;
using MaterialDesignColors;
using MaterialDesignColors.ColorManipulation;
using MaterialDesignThemes.Wpf;

namespace v2rayN.Common;

/// <summary>
/// UtCY colours for the light and dark theme. The same values feed the Ut.* brushes used by our own
/// styles and the MaterialDesign theme used by the stock controls.
/// </summary>
internal static class UtPalette
{
    private sealed record Shades(
        string Window, string Sidebar, string Card, string Border, string Hover,
        string Text, string TextMuted, string Accent, string AccentText,
        string FieldBorder, string Scroll, string Good, string Slow, string Failed);

    private static readonly Shades _dark = new(
        "#0F1518", "#0B1012", "#161E22", "#26323A", "#1E292E",
        "#E6EDF0", "#93A5AE", "#2BB9D1", "#03222A",
        "#46565F", "#3A4A53", "#4CC38A", "#E2A03F", "#F0716B");

    private static readonly Shades _light = new(
        "#F3F6F7", "#E8EEF0", "#FFFFFF", "#D8E1E4", "#DFE8EB",
        "#14232A", "#566973", "#0B7C93", "#FFFFFF",
        "#8A9BA3", "#B7C4CA", "#177A4C", "#9A5F0B", "#C23B37");

    private static Shades _current = _light;

    /// <param name="theme">Theme with its base already set to light or dark.</param>
    /// <param name="customAccent">Colour picked by the user, or null for the UtCY accent.</param>
    public static void Apply(Theme theme, bool isDark, Color? customAccent)
    {
        var shades = isDark ? _dark : _light;
        _current = shades;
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
        Set("Ut.AccentSoft", Color.FromArgb(isDark ? (byte)0x2E : (byte)0x1F, accent.R, accent.G, accent.B));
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
    }

    public static Color TitleBar(bool isDark)
    {
        return Parse((isDark ? _dark : _light).Sidebar);
    }

    private static void Set(string key, Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        Application.Current.Resources[key] = brush;
    }

    private static Color Parse(string value)
    {
        return (Color)ColorConverter.ConvertFromString(value);
    }
}
