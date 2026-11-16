using System;
using System.Globalization;
using Avalonia.Data.Converters;

namespace JH_PACKAGE.Converters;

/// <summary>SelectedIndex == ConverterParameter 이면 true (활성 탭 표시용).</summary>
public class IndexActiveConverter : IValueConverter
{
    public static readonly IndexActiveConverter Instance = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is int i && parameter is string s && int.TryParse(s, out int p))
            return i == p;
        return false;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
