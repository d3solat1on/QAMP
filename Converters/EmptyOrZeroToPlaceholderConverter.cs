using System.Globalization;
using System.Windows.Data;

namespace QAMP.Converters;

public class EmptyOrZeroToPlaceholderConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        string placeholder = parameter is string str && !string.IsNullOrWhiteSpace(str)
            ? str
            : "N/A";

        if (value is null)
            return placeholder;

        if (value is string text)
            return string.IsNullOrWhiteSpace(text) ? placeholder : text;

        switch (value)
        {
            case int i when i <= 0:
            case uint ui when ui == 0:
            case long l when l <= 0:
            case double d when d <= 0:
            case float f when f <= 0:
                return placeholder;
        }

        return value;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return Binding.DoNothing;
    }
}