using System.Windows.Media;
using v2rayN.Common;

namespace v2rayN.ViewModels;

/// <summary>
/// A theme with a small preview of its colours
/// </summary>
public class ThemeOption
{
    public string Name { get; }

    public string Title { get; }

    public Brush Sidebar { get; }

    public Brush Window { get; }

    public Brush Card { get; }

    public Brush Line { get; }

    public Brush Accent { get; }

    public ThemeOption(string name, string title)
    {
        Name = name;
        Title = title;

        // Half dark, half light, whatever Windows uses at the moment
        var isSystem = name == nameof(ETheme.FollowSystem);
        var shades = UtPalette.Get(isSystem ? nameof(ETheme.Light) : name);
        Sidebar = ToBrush(isSystem ? UtPalette.Get(nameof(ETheme.Dark)).Sidebar : shades.Sidebar);
        Window = ToBrush(shades.Window);
        Card = ToBrush(shades.Card);
        Line = ToBrush(shades.Scroll);
        Accent = ToBrush(shades.Accent);
    }

    private static SolidColorBrush ToBrush(string color)
    {
        var brush = new SolidColorBrush(UtPalette.Parse(color));
        brush.Freeze();
        return brush;
    }
}
