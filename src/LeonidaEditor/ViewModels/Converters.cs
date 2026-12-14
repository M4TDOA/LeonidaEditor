using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace LeonidaEditor.ViewModels;

/// <summary>Visible when the value is false, null, empty or zero.</summary>
public sealed class VisibleWhenEmptyConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        IsEmpty(value) ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();

    internal static bool IsEmpty(object? value) => value switch
    {
        null => true,
        bool b => !b,
        string s => string.IsNullOrWhiteSpace(s),
        int i => i == 0,
        System.Collections.ICollection c => c.Count == 0,
        _ => false,
    };
}

/// <summary>Visible when the value is true, non-null, non-empty or non-zero.</summary>
public sealed class VisibleWhenSetConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        VisibleWhenEmptyConverter.IsEmpty(value) ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class InverseBoolConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is not true;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => value is not true;
}
