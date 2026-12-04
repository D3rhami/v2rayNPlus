using System.Globalization;
using System.Windows.Data;

namespace v2rayN.Converters;

public class CountryNameConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var iso = value as string;
        if (iso.IsNullOrEmpty())
        {
            return string.Empty;
        }
        if (iso.Equals(ServiceLib.Helper.CountryHint.Unknown, StringComparison.OrdinalIgnoreCase))
        {
            return ServiceLib.Helper.CountryHint.Unknown;
        }
        var name = ServiceLib.Helper.CountryHint.DisplayName(iso);
        return name.IsNullOrEmpty() ? iso : name;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value ?? string.Empty;
    }
}
