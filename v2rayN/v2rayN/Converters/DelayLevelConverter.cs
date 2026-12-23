namespace v2rayN.Converters;

/// <summary>
/// The styles choose the colour, so that it follows the theme and the selection. None as long as there is no
/// result, for example while the server is tested.
/// </summary>
public class DelayLevelConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
    {
        var delay = value?.ToString().ToInt() ?? 0;
        return delay == 0 ? "None" : ConnectionHandler.GetPingLevel(delay).ToString();
    }

    public object? ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
    {
        return null;
    }
}
