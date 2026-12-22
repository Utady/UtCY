namespace v2rayN.Converters;

/// <summary>
/// The styles choose the colour, so that it follows the theme and the selection
/// </summary>
public class DelayLevelConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
    {
        return value.ToString().ToInt() switch
        {
            <= 0 => "Failed",
            <= 500 => "Good",
            _ => "Slow"
        };
    }

    public object? ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
    {
        return null;
    }
}
